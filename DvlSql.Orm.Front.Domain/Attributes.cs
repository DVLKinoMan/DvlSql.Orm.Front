namespace DvlSql.Orm.Front.Domain;

[AttributeUsage(AttributeTargets.Property, AllowMultiple = true)]
public class FilterAttribute : Attribute
{
    public DvlFilterType? Type { get; set; } = null;
    public int Order { get; set; } = 0;
    public string? DisplayName { get; set; }
    
    public FilterAttribute()
    {
    }

    public FilterAttribute(DvlFilterType type, int order = 0, string? displayName = null)
    {
        Type = type;
        Order = order;
        DisplayName = displayName;
    }
}

[AttributeUsage(AttributeTargets.Property)]
public class SelectAttribute : Attribute
{
    public bool Value { get; set; } = true;
    public int Order { get; set; } = 0;
    public string? DisplayName { get; set; }

    public SelectAttribute()
    {
    }
    
    public SelectAttribute(bool value, int order = 0, string? displayName = null)
    {
        Value = value;
        Order = order;
        DisplayName = displayName;
    }
}

[AttributeUsage(AttributeTargets.Property)]
public class IncludeAttribute : Attribute
{
    public bool WithSelects { get; set; } = true;
    public bool WithFilters { get; set; }
    public bool WithInsideIncludes { get; set; }
    public int Order { get; set; } = 0;

    public IncludeAttribute()
    {
    }

    public IncludeAttribute(int order = 0, bool withSelects = true, bool withFilters = false, bool withInsideIncludes = false)
    {
        Order = order;
        WithSelects = withSelects;
        WithFilters = withFilters;
        WithInsideIncludes = withInsideIncludes;
    }
}