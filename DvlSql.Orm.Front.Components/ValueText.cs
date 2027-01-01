using System.Globalization;
using DvlSql.Orm.Front.Domain;

namespace DvlSql.Orm.Front.Components;

/// <summary>
/// Converts values of simple properties to text and back
/// </summary>
internal static class ValueText
{
    private const string InputDateFormat = "yyyy-MM-ddTHH:mm";
    private const string Empty = "—";

    /// <summary>
    /// Text to show in the grid and in the details
    /// </summary>
    public static string Format(IEnumerable<object> values) => string.Join(", ", values.Select(Format));

    /// <summary>
    /// The same, but a foreign key is shown as the row it points to when that row is loaded
    /// </summary>
    public static string Format(DvlSqlEntityBase root, SelectMetadata field)
    {
        if (field is { ReferenceType: not null, Navigation: not null } && field.GetOwner(root) is { } owner
            && field.Navigation.GetValue(owner) is { } reference
            && Equals(EntityTypes.GetId(reference), field.Property.GetValue(owner)))
            return EntityTypes.GetText(reference);
        // For places which can show only text, the value itself can be a very long data URL
        if (field.IsImage)
            return field.GetValues(root).Any(v => ImageSource.Get(v) != null) ? "Image" : string.Empty;

        return Format(field.GetValues(root));
    }

    private static string Format(object value) =>
        value switch
        {
            DateTime d => d.ToString(d.TimeOfDay == TimeSpan.Zero ? "dd MMM yyyy" : "dd MMM yyyy HH:mm"),
            bool b => b ? "Yes" : "No",
            decimal d => d.ToString("N2"),
            double d => d.ToString("N2"),
            _ => value.ToString() ?? Empty
        };

    /// <summary>
    /// Text for an input, <see cref="TryParse"/> gives the same value from it
    /// </summary>
    public static string ToInput(object? value) =>
        value switch
        {
            null or byte[] => string.Empty,
            // The format of the browser date input doesn't depend on the language
            DateTime d => d.ToString(d.Second == 0 ? InputDateFormat : $"{InputDateFormat}:ss",
                CultureInfo.InvariantCulture),
            _ => Convert.ToString(value, CultureInfo.CurrentCulture) ?? string.Empty
        };

    /// <summary>
    /// Empty text gives null. Returns false when the text doesn't fit the type
    /// </summary>
    public static bool TryParse(Type type, string text, out object? value)
    {
        value = null;
        if (text.Length == 0)
            return true;

        // Without thousands separators: "1,5" must not become 15
        const NumberStyles real = NumberStyles.Float;
        const NumberStyles whole = NumberStyles.Integer;
        var culture = CultureInfo.CurrentCulture;

        value = type switch
        {
            _ when type == typeof(string) => text,
            _ when type == typeof(bool) => bool.TryParse(text, out bool v) ? v : null,
            _ when type == typeof(int) => int.TryParse(text, whole, culture, out int v) ? v : null,
            _ when type == typeof(long) => long.TryParse(text, whole, culture, out long v) ? v : null,
            _ when type == typeof(short) => short.TryParse(text, whole, culture, out short v) ? v : null,
            _ when type == typeof(byte) => byte.TryParse(text, whole, culture, out byte v) ? v : null,
            _ when type == typeof(decimal) => decimal.TryParse(text, real, culture, out decimal v) ? v : null,
            _ when type == typeof(double) => double.TryParse(text, real, culture, out double v) ? v : null,
            _ when type == typeof(float) => float.TryParse(text, real, culture, out float v) ? v : null,
            _ when type == typeof(Guid) => Guid.TryParse(text, out Guid v) ? v : null,
            _ when type == typeof(DateTime) => DateTime.TryParse(text, CultureInfo.InvariantCulture, out DateTime v)
                ? v
                : null,
            _ => null
        };

        return value != null;
    }

    public static string GetTypeName(Type type) =>
        IsWholeNumber(type) ? "whole number"
        : IsNumber(type) ? "number"
        : type == typeof(DateTime) ? "date"
        : type == typeof(Guid) ? "GUID"
        : type == typeof(byte[]) ? "image"
        : "value";

    public static bool IsNumber(Type type) =>
        IsWholeNumber(type) || type == typeof(decimal) || type == typeof(double) || type == typeof(float);

    public static bool IsWholeNumber(Type type) =>
        type == typeof(int) || type == typeof(long) || type == typeof(short) || type == typeof(byte);
}
