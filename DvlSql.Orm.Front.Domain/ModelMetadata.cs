using System.Reflection;
using DvlSql.Orm.Extensions;

namespace DvlSql.Orm.Front.Domain;

public class ModelMetadata
{
    public Type EntityType { get; set; } = typeof(object);
    public string EntityName { get; set; } = string.Empty;
    public List<SelectMetadata> Selects { get; set; } = [];
    public List<IDvlFilter> Filters { get; set; } = [];
    public List<string> Includes { get; set; } = [];
}

public class SelectMetadata(PropertyInfo propInfo, string? displayName = null)
{
    public string DisplayName { get; set; } = displayName ?? PropertyHelpers.GetPropertyName(propInfo) ?? propInfo.Name;
    public PropertyInfo Property { get; set; } = propInfo;
}