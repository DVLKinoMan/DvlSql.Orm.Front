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
    public string DisplayName => ToPlural(
        EntityName.Length > ModelSuffix.Length && EntityName.EndsWith(ModelSuffix, StringComparison.Ordinal)
            ? EntityName[..^ModelSuffix.Length]
            : EntityName);

    public List<SelectMetadata> Selects { get; set; } = [];

    /// <summary>
    /// Filters available for the model. These are shared templates: copy them before setting values
    /// </summary>
    public List<IDvlFilter> Filters { get; set; } = [];

    public List<string> Includes { get; set; } = [];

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
}
