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
        string? propPathBefore = null)
    {
        var metadata = new ModelMetadata
        {
            EntityType = entityType,
            EntityName = entityType.Name
        };

        List<Type> path = [..ancestors, entityType];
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
            if (selectAttribute is { Value: true })
                selects.Add((new SelectMetadata(property, selectAttribute.DisplayName, parents),
                    selectAttribute.Order));

            // Process Include attributes
            var includeAttribute = property.GetCustomAttribute<IncludeAttribute>();
            var includeType = property.PropertyType.GetRealType();
            // Models can reference each other, don't follow the cycle
            if (includeAttribute == null || path.Contains(includeType))
                continue;

            string propPath = GetPropName(property, propPathBefore);
            metadata.Includes.Add(propPath);

            var propMetadata = BuildMetadata(includeType, [..parents, property], path, propPath);
            if (includeAttribute.WithInsideIncludes)
                metadata.Includes.AddRange(propMetadata.Includes);
            if (includeAttribute.WithFilters)
                filters.AddRange(propMetadata.Filters.Select(f => (f, includeAttribute.Order)));
            if (includeAttribute.WithSelects)
                selects.AddRange(propMetadata.Selects
                    // Without inside includes deeper models are not loaded, so there is nothing to show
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

        return metadata;
    }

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