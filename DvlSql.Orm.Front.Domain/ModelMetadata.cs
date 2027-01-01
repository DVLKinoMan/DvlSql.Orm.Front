using System.Collections;
using System.Reflection;
using Dvali.Orm.Extensions;

namespace DvlSql.Orm.Front.Domain;

public class ModelMetadata
{
    public Type EntityType { get; set; } = typeof(object);
    public string EntityName { get; set; } = string.Empty;

    /// <summary>
    /// Plural name to show to the user: "Persons" for PersonModel, "Countries" for CountryModel
    /// </summary>
    public string DisplayName => ToPlural(SingularName);

    /// <summary>
    /// Name of one row: "Person" for PersonModel. Page addresses start with it too
    /// </summary>
    public string SingularName =>
        EntityName.Length > ModelSuffix.Length && EntityName.EndsWith(ModelSuffix, StringComparison.Ordinal)
            ? EntityName[..^ModelSuffix.Length]
            : EntityName;

    public List<SelectMetadata> Selects { get; set; } = [];

    /// <summary>
    /// Filters available for the model. These are shared templates: copy them before setting values
    /// </summary>
    public List<IDvlFilter> Filters { get; set; } = [];

    public List<string> Includes { get; set; } = [];

    /// <summary>
    /// Includes to send to the API: "Country/Address" loads Country too, so only the longest paths are needed
    /// </summary>
    public List<string> GetLongestIncludes() =>
        Includes
            .Where(i => !Includes.Any(other => other.StartsWith($"{i}/", StringComparison.Ordinal)))
            .Distinct()
            .ToList();

    /// <summary>
    /// Null when rows have no details
    /// </summary>
    public ActionMetadata? Viewing { get; set; }

    /// <summary>
    /// Null when rows can't be edited
    /// </summary>
    public ActionMetadata? Editing { get; set; }

    /// <summary>
    /// For a list page which turns editing on although the model doesn't: inline and in a dialog, without foreign keys
    /// </summary>
    public ActionMetadata? DefaultEditing { get; set; }

    /// <summary>
    /// Null when rows can't be added
    /// </summary>
    public ActionMetadata? Adding { get; set; }

    /// <summary>
    /// Rows can be deleted
    /// </summary>
    public bool IsDeletable { get; set; }

    /// <summary>
    /// Picture of the row, from [Image]. Null when the model has none
    /// </summary>
    public SelectMetadata? Image { get; set; }

    private const string ModelSuffix = "Model";

    private static string ToPlural(string name) =>
        name switch
        {
            [.., not ('a' or 'e' or 'i' or 'o' or 'u'), 'y'] => $"{name[..^1]}ies",
            [.., 's' or 'x' or 'z'] or [.., 'c' or 's', 'h'] => $"{name}es",
            _ => $"{name}s"
        };
}

/// <param name="propInfo">Property to show</param>
/// <param name="displayName">Column title</param>
/// <param name="parents">Navigation properties leading from the root model to <paramref name="propInfo"/></param>
public class SelectMetadata(
    PropertyInfo propInfo,
    string? displayName = null,
    IReadOnlyList<PropertyInfo>? parents = null)
{
    public string DisplayName { get; set; } = displayName ?? PropertyHelpers.GetPropertyName(propInfo) ?? propInfo.Name;
    public PropertyInfo Property { get; set; } = propInfo;
    public IReadOnlyList<PropertyInfo> Parents { get; } = parents ?? [];

    /// <summary>
    /// Type without Nullable
    /// </summary>
    public Type ValueType => Nullable.GetUnderlyingType(Property.PropertyType) ?? Property.PropertyType;

    /// <summary>
    /// False for int and string, true for int? and string?
    /// </summary>
    public bool IsNullable { get; } = CanBeNull(propInfo);

    /// <summary>
    /// The value is a picture, from [Image]
    /// </summary>
    public bool IsImage { get; } = propInfo.IsDefined(typeof(ImageAttribute));

    /// <summary>
    /// Model which a foreign key points to, from [ForeignKey(typeof(...))]. Null for other properties
    /// </summary>
    public Type? ReferenceType { get; } = propInfo.GetCustomAttribute<ForeignKeyAttribute>()?.Type;

    /// <summary>
    /// Property with the model of the foreign key: Country for CountryId. Null when there is none
    /// </summary>
    public PropertyInfo? Navigation { get; } = GetNavigation(propInfo);

    /// <summary>
    /// How this column opens the details of the row. Columns of included models belong to another row, so they don't
    /// </summary>
    public ViewableAttribute? ViewTrigger { get; } = GetTrigger<ViewableAttribute>(propInfo, parents);

    /// <summary>
    /// How this column opens the edit form of the row
    /// </summary>
    public EditableAttribute? EditTrigger { get; } = GetTrigger<EditableAttribute>(propInfo, parents);

    /// <summary>
    /// Path from the root model, for example "Country.Name"
    /// </summary>
    public string PropertyPath => string.Join('.', Parents.Append(Property).Select(p => p.Name));

    /// <summary>
    /// Path in the format used by the API, the same as in filters and includes, for example "Country/Name"
    /// </summary>
    public string QueryPath =>
        string.Join('/', Parents.Append(Property).Select(p => PropertyHelpers.GetPropertyName(p) ?? p.Name));

    /// <summary>
    /// True when the path goes through a collection, so one row can have several values
    /// </summary>
    public bool IsInCollection => Parents.Any(p => p.PropertyType.IsIEnumerable());

    /// <summary>
    /// Reads the not null values of the property, starting from the root model
    /// </summary>
    public IEnumerable<object> GetValues(object root)
    {
        IEnumerable<object> current = [root];

        foreach (var parent in Parents)
            current = current
                .Select(parent.GetValue)
                .SelectMany(v => v is IEnumerable items ? items.Cast<object?>() : [v])
                .OfType<object>();

        return current.Select(Property.GetValue).OfType<object>();
    }

    /// <summary>
    /// Object which has the property: the root itself or its included model. Null when that is not loaded or is a collection
    /// </summary>
    public DvlSqlEntityBase? GetOwner(DvlSqlEntityBase root)
    {
        var owner = root;
        foreach (var parent in Parents)
            owner = owner == null ? null : parent.GetValue(owner) as DvlSqlEntityBase;

        return owner;
    }

    private static PropertyInfo? GetNavigation(PropertyInfo property)
    {
        if (property.GetCustomAttribute<ForeignKeyAttribute>()?.Type is not { } type)
            return null;

        // There can be several references to the same model: HomeAddressId and WorkAddressId
        var candidates = property.ReflectedType!.GetProperties()
            .Where(p => p.PropertyType == type && p.CanWrite)
            .ToList();
        return candidates.Find(p => property.Name == $"{p.Name}Id")
               ?? (candidates.Count == 1 ? candidates[0] : null);
    }

    private static T? GetTrigger<T>(PropertyInfo property, IReadOnlyList<PropertyInfo>? parents)
        where T : DvlRowActionAttribute =>
        parents is not { Count: > 0 }
        && property.GetCustomAttribute<T>() is { CellTrigger: not DvlCellTrigger.None } attribute
            ? attribute
            : null;

    private static bool CanBeNull(PropertyInfo property)
    {
        if (property.PropertyType.IsValueType)
            return Nullable.GetUnderlyingType(property.PropertyType) != null;

        // Blazor apps have this information only with NullabilityInfoContextSupport in the project file
        if (AppContext.TryGetSwitch("System.Reflection.NullabilityInfoContext.IsSupported", out bool supported)
            && !supported)
            return true;

        return new NullabilityInfoContext().Create(property).WriteState != NullabilityState.NotNull;
    }
}
