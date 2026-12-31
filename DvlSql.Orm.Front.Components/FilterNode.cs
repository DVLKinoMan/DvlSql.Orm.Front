namespace DvlSql.Orm.Front.Components;

/// <summary>
/// Part of the condition built in <see cref="ComponentListPageFilters"/>: a single filter or a group of them
/// </summary>
public abstract class FilterNode
{
    public abstract bool HasError { get; }

    /// <summary>
    /// Filter which is not affected by further editing, or null when nothing is filled in
    /// </summary>
    public abstract IDvlFilter? ToFilter();
}

/// <summary>
/// Filters and nested groups joined with AND or OR
/// </summary>
public sealed class FilterGroup : FilterNode
{
    public bool IsOr { get; set; }

    public List<FilterNode> Children { get; } = [];

    public override bool HasError => Children.Any(c => c.HasError);

    public override IDvlFilter? ToFilter()
    {
        var filters = Children.Select(c => c.ToFilter()).OfType<IDvlFilter>().ToList();

        return filters.Count switch
        {
            0 => null,
            1 => filters[0],
            _ => IsOr ? new DvlOrFilter(filters) : new DvlAndFilter(filters)
        };
    }
}
