using System.Text.Json;

namespace DvlSql.Orm.Front.Components;

/// <summary>
/// Filter offered in the "Add filter" list. It is only copied, never changed
/// </summary>
public sealed record FilterTemplate(IDvlFilter Filter)
{
    public string Name { get; } = (Filter as DvlFilter)?.DisplayName ?? Filter.FilterType.ToString();
}

/// <summary>
/// Single filter added in <see cref="ComponentListPageFilters"/>, together with the values being edited
/// </summary>
public sealed class FilterItem(FilterTemplate template) : FilterNode
{
    private static readonly JsonSerializerOptions CopyOptions = new() { Converters = { new DvlFilterConverter() } };

    public string Name { get; } = template.Name;

    public IDvlFilter Filter { get; } = Copy(template.Filter);

    /// <summary>
    /// Exact filters of value types can't tell "not set" from default (0, false), so it is tracked here
    /// </summary>
    public bool HasExactValue { get; set; }

    private bool IsFilled => Filter switch
    {
        DvlExactMatchFilter<string> => Filter.IsValid(),
        _ when Filter.FilterType == DvlFilterType.ExactValue => HasExactValue,
        _ => Filter.IsValid()
    };

    public override bool HasError => Filter switch
    {
        DvlRangeFilter<int> f => IsReversed(f),
        DvlRangeFilter<long> f => IsReversed(f),
        DvlRangeFilter<double> f => IsReversed(f),
        DvlRangeFilter<decimal> f => IsReversed(f),
        DvlRangeFilter<byte> f => IsReversed(f),
        DvlRangeFilter<DateTime> f => IsReversed(f),
        _ => false
    };

    public override IDvlFilter? ToFilter() => IsFilled ? Copy(Filter) : null;

    private static bool IsReversed<TValue>(DvlRangeFilter<TValue> filter) where TValue : struct =>
        filter is { Start: { } start, End: { } end } && Comparer<TValue>.Default.Compare(start, end) > 0;

    private static IDvlFilter Copy(IDvlFilter filter) =>
        JsonSerializer.Deserialize<IDvlFilter>(JsonSerializer.Serialize(filter, CopyOptions), CopyOptions)!;
}
