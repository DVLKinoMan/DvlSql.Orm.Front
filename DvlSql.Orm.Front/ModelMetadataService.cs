using System.Reflection;
using Microsoft.Extensions.Logging;
using Dvali.Orm.Extensions;
using Microsoft.Extensions.Options;

namespace DvlSql.Orm.Front;

internal class ModelMetadataService : IModelMetadataService
{
    private readonly Dictionary<Type, ModelMetadata> _metadataCache = new();
    private readonly ILogger<IModelMetadataService> _logger;
    private readonly DvlSqlOrmFrontOptions _options;

    public ModelMetadataService(IOptions<DvlSqlOrmFrontOptions> options, ILogger<ModelMetadataService> logger)
    {
        _logger = logger;
        _options = options.Value;
        Initialize(_options.AssembliesToScan);
    }

    public void Initialize(IEnumerable<Assembly> assemblies)
    {
        _logger.LogInformation("Initializing model metadata cache...");

        var entityTypes = assemblies
            .SelectMany(a => a.GetTypes())
            .Where(t => !t.IsAbstract && t.IsClass && t.IsSubclassOf(typeof(DvlSqlEntityBase)))
            .ToList();

        foreach (var entityType in entityTypes)
        {
            var metadata = BuildMetadata(entityType, [], []);
            _metadataCache[entityType] = metadata;

            _logger.LogInformation(
                "Cached metadata for {EntityName}: {FilterCount} filters, {IncludeCount} includes",
                metadata.EntityName,
                metadata.Filters.Count,
                metadata.Includes.Count);
        }

        _logger.LogInformation("Model metadata cache initialized with {Count} models.", _metadataCache.Count);
    }

    /// <summary>
    /// Builds metadata for the type. Paths in the result start from the root model, so the result
    /// of a nested type depends on where it is included and can't be shared between models
    /// </summary>
    private static ModelMetadata BuildMetadata(Type entityType, List<PropertyInfo> parents, List<Type> ancestors,
        string? propPathBefore = null, bool isIncludeEditable = false)
    {
        var metadata = new ModelMetadata
        {
            EntityType = entityType,
            EntityName = entityType.Name
        };

        List<Type> path = [..ancestors, entityType];
        bool isRoot = parents.Count == 0;
        bool allViewable = isRoot && IsOn<ViewableAttribute>(entityType);
        bool allEditable = isRoot ? IsOn<EditableAttribute>(entityType) : isIncludeEditable;
        bool allAddable = IsOn<AddableAttribute>(entityType);
        List<(SelectMetadata Field, int Order)> viewFields = [];
        List<(SelectMetadata Field, int Order)> editFields = [];
        List<(SelectMetadata Field, int Order)> defaultEditFields = [];
        List<(SelectMetadata Field, int Order)> addFields = [];
        List<(IDvlFilter Filter, int Order)> filters = [];
        List<(SelectMetadata Select, int Order)> selects = [];
        var properties = entityType.GetProperties(BindingFlags.Public | BindingFlags.Instance);
        foreach (var property in properties)
        {
            // Process Filter attributes
            foreach (var filterAttribute in property.GetCustomAttributes<FilterAttribute>())
                filters.Add((GetFilter(property, filterAttribute, propPathBefore), filterAttribute.Order));

            // Process Select attributes
            var selectAttribute = property.GetCustomAttribute<SelectAttribute>();
            var viewable = property.GetCustomAttribute<ViewableAttribute>();
            var editable = property.GetCustomAttribute<EditableAttribute>();
            var addable = property.GetCustomAttribute<AddableAttribute>();
            var field = new SelectMetadata(property,
                selectAttribute?.DisplayName ?? viewable?.DisplayName ?? editable?.DisplayName ?? addable?.DisplayName,
                parents);
            bool isImage = field.IsImage;
            if (isImage && property.PropertyType != typeof(string) && property.PropertyType != typeof(byte[]))
                throw new InvalidOperationException(
                    $"[Image] of {entityType.Name}.{property.Name} works only with string and byte[]");
            if (isImage)
                metadata.Image ??= field;
            bool isSelected = selectAttribute is { Value: true };
            if (isSelected)
                selects.Add((field, selectAttribute!.Order));

            // Process Viewable, Editable and Addable attributes
            bool isColumn = property.CanWrite && (property.IsPrimitive() || isImage) && !property.IsIgnored();
            bool isPrimaryKey = property.IsDefined(typeof(PrimaryKeyAttribute));
            // The key is in the title of the details, so it is a separate field only when asked
            if (viewable == null
                    ? isSelected || (allViewable && isColumn && !isPrimaryKey)
                    : viewable.Value && (property.IsPrimitive() || isImage))
                viewFields.Add((field, GetOrder(viewable)));

            // Generated keys are set by the database
            if ((isRoot || isIncludeEditable) && isColumn && !property.IsAutoGenerated())
            {
                if ((editable?.Value ?? allEditable) && !isPrimaryKey)
                    editFields.Add((field, GetOrder(editable)));
                if (!isPrimaryKey && editable is not { Value: false } && !IsForeignKey(property))
                    defaultEditFields.Add((field, GetOrder(editable)));
                if (isRoot && (addable?.Value ?? allAddable))
                    addFields.Add((field, GetOrder(addable)));
            }

            int GetOrder(DvlActionAttribute? attribute) =>
                attribute is { Order: not 0 } ? attribute.Order : selectAttribute?.Order ?? 0;

            // Process Include attributes
            var includeAttribute = property.GetCustomAttribute<IncludeAttribute>();
            var includeType = property.PropertyType.GetRealType();
            // Models can reference each other, don't follow the cycle
            if (includeAttribute == null || path.Contains(includeType))
                continue;

            string propPath = GetPropName(property, propPathBefore);
            metadata.Includes.Add(propPath);

            // One value in a row can't edit several models of a collection
            bool canEditInside = includeAttribute.Editable && (isRoot || isIncludeEditable)
                                                           && !property.PropertyType.IsIEnumerable();
            var propMetadata = BuildMetadata(includeType, [..parents, property], path, propPath, canEditInside);
            if (canEditInside)
            {
                var insideFields = propMetadata.Editing!.Fields
                    .Where(s => includeAttribute.WithInsideIncludes || s.Parents.Count == parents.Count + 1)
                    .Select(s => (s, includeAttribute.Order))
                    .ToList();
                editFields.AddRange(insideFields);
                defaultEditFields.AddRange(insideFields);
            }
            if (includeAttribute.WithInsideIncludes)
                metadata.Includes.AddRange(propMetadata.Includes);
            if (includeAttribute.WithFilters)
                filters.AddRange(propMetadata.Filters.Select(f => (f, includeAttribute.Order)));
            if (includeAttribute.WithSelects)
                selects.AddRange(propMetadata.Selects
                    // Without inside includes deeper models are not loaded, so there is nothing to show
                    .Where(s => includeAttribute.WithInsideIncludes || s.Parents.Count == parents.Count + 1)
                    .Select(s => (s, includeAttribute.Order)));
            if (viewable is not { Value: false })
                viewFields.AddRange(propMetadata.Viewing!.Fields
                    .Where(s => includeAttribute.WithInsideIncludes || s.Parents.Count == parents.Count + 1)
                    .Select(s => (s, includeAttribute.Order)));
        }

        metadata.Filters = filters
            .OrderBy(f => f.Order)
            .Select(f => f.Filter)
            .ToList();
        metadata.Selects = selects
            .OrderBy(s => s.Order)
            .Select(s => s.Select)
            .ToList();
        metadata.Viewing = GetAction<ViewableAttribute>(entityType, viewFields)
                           // The model including this one needs the fields even when this one has no details
                           ?? (isRoot ? null : new ActionMetadata([], Sort(viewFields)));
        metadata.Editing = isRoot
            ? GetAction<EditableAttribute>(entityType, editFields)
            : new ActionMetadata([], Sort(editFields));
        metadata.DefaultEditing = defaultEditFields.Count == 0
            ? null
            : new ActionMetadata([new EditableAttribute { Inline = true, Dialog = true }], Sort(defaultEditFields));
        metadata.Adding = GetAction<AddableAttribute>(entityType, addFields);
        metadata.IsDeletable = entityType.GetCustomAttribute<DeletableAttribute>() is { Value: true };

        return metadata;
    }

    private static bool IsOn<T>(Type entityType) where T : DvlActionAttribute =>
        entityType.GetCustomAttribute<T>() is { Value: true };

    // Without the attribute on the model the action exists only if some properties are marked with it
    private static ActionMetadata? GetAction<T>(Type entityType, List<(SelectMetadata Field, int Order)> fields)
        where T : DvlActionAttribute
    {
        List<T> attributes = entityType.GetCustomAttribute<T>() is { Value: true } attribute
            ? [attribute]
            : entityType.GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .Select(p => p.GetCustomAttribute<T>())
                .OfType<T>()
                .Where(a => a.Value)
                .ToList();

        return attributes.Count == 0 || fields.Count == 0
            ? null
            : new ActionMetadata(attributes, Sort(fields));
    }

    private static List<SelectMetadata> Sort(List<(SelectMetadata Field, int Order)> fields) =>
        fields.OrderBy(f => f.Order).Select(f => f.Field).ToList();

    // Models on the front don't have to repeat [ForeignKey], so names like CountryId count too
    private static bool IsForeignKey(PropertyInfo property) =>
        property.IsDefined(typeof(ForeignKeyAttribute))
        || property.Name.EndsWith("Id", StringComparison.Ordinal)
        || property.Name.EndsWith("ID", StringComparison.Ordinal);

    private static IDvlFilter GetFilter(PropertyInfo propInfo, FilterAttribute filterAttribute,
        string? propPath = null) =>
        (filterAttribute.Type ?? GetDefaultFilterType(propInfo)) switch
        {
            DvlFilterType.PatternString => new DvlPatternStringFilter(null, null,
                GetPropName(propInfo, propPath),
                filterAttribute.DisplayName),
            DvlFilterType.ExactValue => GetExactFilter(propInfo, filterAttribute, propPath),
            DvlFilterType.Range => GetRangeFilter(propInfo, filterAttribute, propPath),
            // DvlFilterType.ContainsCollection => new
            _ => throw new NotImplementedException($"Filter type not implemented: {filterAttribute.Type}")
        };

    private static DvlFilterType GetDefaultFilterType(PropertyInfo propInfo)
    {
        var type = propInfo.PropertyType.GetRealType();

        return type == typeof(string) ? DvlFilterType.PatternString
            : type == typeof(bool) ? DvlFilterType.ExactValue
            : DvlFilterType.Range;
    }

    private static string GetPropName(PropertyInfo propInfo, string? propPath = null)
        => (propPath == null ? string.Empty : $"{propPath}/") +
           (PropertyHelpers.GetPropertyName(propInfo) ?? propInfo.Name);

    private static IDvlFilter GetExactFilter(PropertyInfo propInfo, FilterAttribute filterAttribute,
        string? propPath = null) =>
        propInfo.PropertyType.GetRealType() switch
        {
            Type t when t == typeof(string) => new DvlExactMatchFilter<string>(GetPropName(propInfo, propPath),
                filterAttribute.DisplayName),
            Type t when t == typeof(int) => new DvlExactMatchFilter<int>(GetPropName(propInfo, propPath),
                filterAttribute.DisplayName),
            Type t when t == typeof(long) => new DvlExactMatchFilter<long>(GetPropName(propInfo, propPath),
                filterAttribute.DisplayName),
            Type t when t == typeof(double) => new DvlExactMatchFilter<double>(GetPropName(propInfo, propPath),
                filterAttribute.DisplayName),
            Type t when t == typeof(decimal) => new DvlExactMatchFilter<decimal>(GetPropName(propInfo, propPath),
                filterAttribute.DisplayName),
            Type t when t == typeof(DateTime) => new DvlExactMatchFilter<DateTime>(GetPropName(propInfo, propPath),
                filterAttribute.DisplayName),
            Type t when t == typeof(bool) => new DvlExactMatchFilter<bool>(GetPropName(propInfo, propPath),
                filterAttribute.DisplayName),
            Type t when t == typeof(byte) => new DvlExactMatchFilter<byte>(GetPropName(propInfo, propPath),
                filterAttribute.DisplayName),
            _ => throw new NotImplementedException($"Unknown filter type: {propInfo.PropertyType.GetRealType()}")
        };

    private static IDvlFilter GetRangeFilter(PropertyInfo propInfo, FilterAttribute filterAttribute,
        string? propPath = null) =>
        propInfo.PropertyType.GetRealType() switch
        {
            Type t when t == typeof(int) => new DvlRangeFilter<int>(GetPropName(propInfo, propPath),
                filterAttribute.DisplayName),
            Type t when t == typeof(long) => new DvlRangeFilter<long>(GetPropName(propInfo, propPath),
                filterAttribute.DisplayName),
            Type t when t == typeof(double) => new DvlRangeFilter<double>(GetPropName(propInfo, propPath),
                filterAttribute.DisplayName),
            Type t when t == typeof(decimal) => new DvlRangeFilter<decimal>(GetPropName(propInfo, propPath),
                filterAttribute.DisplayName),
            Type t when t == typeof(DateTime) => new DvlRangeFilter<DateTime>(GetPropName(propInfo, propPath),
                filterAttribute.DisplayName),
            // There is no range of booleans, only the exact value makes sense
            Type t when t == typeof(bool) => new DvlExactMatchFilter<bool>(GetPropName(propInfo, propPath),
                filterAttribute.DisplayName),
            Type t when t == typeof(byte) => new DvlRangeFilter<byte>(GetPropName(propInfo, propPath),
                filterAttribute.DisplayName),
            _ => throw new NotImplementedException($"Unknown filter type: {propInfo.PropertyType.GetRealType()}")
        };

    // private static IDvlFilter GetContainsCollectionFilter(PropertyInfo propInfo, FilterAttribute filterAttribute, string? propPath = null) =>
    //     propInfo.PropertyType.GetRealType() switch
    //     {
    //         Type t when t == typeof(string) => new DvlContainsCollectionFilter<string>(GetPropName(propInfo, propPath), filterAttribute.DisplayName),
    //         Type t when t == typeof(int) => new DvlExactMatchFilter<int>(GetPropName(propInfo, propPath), filterAttribute.DisplayName),
    //         Type t when t == typeof(long) => new DvlExactMatchFilter<long>(GetPropName(propInfo, propPath), filterAttribute.DisplayName),
    //         Type t when t == typeof(double) => new DvlExactMatchFilter<double>(GetPropName(propInfo, propPath), filterAttribute.DisplayName),
    //         Type t when t == typeof(decimal) => new DvlExactMatchFilter<decimal>(GetPropName(propInfo, propPath), filterAttribute.DisplayName),
    //         Type t when t == typeof(DateTime) => new DvlExactMatchFilter<DateTime>(GetPropName(propInfo, propPath), filterAttribute.DisplayName),
    //         Type t when t == typeof(bool) => new DvlExactMatchFilter<bool>(GetPropName(propInfo, propPath), filterAttribute.DisplayName),
    //         Type t when t == typeof(byte) => new DvlExactMatchFilter<byte>(GetPropName(propInfo, propPath), filterAttribute.DisplayName),
    //         _ => throw new NotImplementedException($"Unknown filter type: {propInfo.PropertyType.GetRealType()}")
    //     };

    public ModelMetadata? GetMetadata(Type entityType)
    {
        return _metadataCache.TryGetValue(entityType, out var metadata) ? metadata : null;
    }

    public ModelMetadata? GetMetadata<TEntity>() where TEntity : DvlSqlEntityBase
    {
        return GetMetadata(typeof(TEntity));
    }

    public IEnumerable<ModelMetadata> GetAllMetadata()
    {
        return _metadataCache.Values;
    }

    public bool HasMetadata(Type entityType)
    {
        return _metadataCache.ContainsKey(entityType);
    }
}