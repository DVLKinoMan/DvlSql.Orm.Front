using System.Text.Json;

namespace DvlSql.Orm.Front.Components;

/// <summary>
/// Filter which can be picked in <see cref="ComponentListPageFilters"/>, together with the values being edited
/// </summary>
internal sealed class FilterItem(IDvlFilter template)
{
    private static readonly JsonSerializerOptions CopyOptions = new() { Converters = { new DvlFilterConverter() } };

    public string Name { get; } = (template as DvlFilter)?.DisplayName ?? template.FilterType.ToString();

    public IDvlFilter Filter { get; private set; } = Copy(template);

    /// <summary>
    /// Exact filters of value types can't tell "not set" from default (0, false), so it is tracked here
    /// </summary>
    public bool HasExactValue { get; set; }

    public bool IsFilled => Filter switch
    {
        DvlExactMatchFilter<string> => Filter.IsValid(),
        _ when Filter.FilterType == DvlFilterType.ExactValue => HasExactValue,
        _ => Filter.IsValid()
    };

    public bool HasError => Filter switch
    {
        DvlRangeFilter<int> f => IsReversed(f),
        DvlRangeFilter<long> f => IsReversed(f),
        DvlRangeFilter<double> f => IsReversed(f),
        DvlRangeFilter<decimal> f => IsReversed(f),
        DvlRangeFilter<byte> f => IsReversed(f),
        DvlRangeFilter<DateTime> f => IsReversed(f),
        _ => false
    };

    public void Reset()
    {
        Filter = Copy(template);
        HasExactValue = false;
    }

    /// <summary>
    /// Copy of the filter which is not affected by further editing
    /// </summary>
    public IDvlFilter ToFilter() => Copy(Filter);

    private static bool IsReversed<TValue>(DvlRangeFilter<TValue> filter) where TValue : struct =>
        filter is { Start: { } start, End: { } end } && Comparer<TValue>.Default.Compare(start, end) > 0;

    private static IDvlFilter Copy(IDvlFilter filter) =>
        JsonSerializer.Deserialize<IDvlFilter>(JsonSerializer.Serialize(filter, CopyOptions), CopyOptions)!;
}
