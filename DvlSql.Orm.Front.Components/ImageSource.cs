namespace DvlSql.Orm.Front.Components;

/// <summary>
/// Converts values of image properties to something the browser can show
/// </summary>
internal static class ImageSource
{
    /// <summary>
    /// Value for src. Null when there is no image, or the text can't be an address of an image
    /// </summary>
    public static string? Get(object? value) =>
        value switch
        {
            byte[] { Length: > 0 } bytes => FromBytes(bytes),
            string text when IsAddress(text.Trim()) => text.Trim(),
            _ => null
        };

    public static string FromBytes(byte[] bytes) =>
        $"data:{GetContentType(bytes) ?? "image/png"};base64,{Convert.ToBase64String(bytes)}";

    public static bool IsData(string text) => text.StartsWith("data:", StringComparison.OrdinalIgnoreCase);

    public static bool IsWebAddress(string text) =>
        Uri.TryCreate(text, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https" && uri.Host.Length > 0;

    /// <summary>
    /// Recognizes the format by the first bytes. Null when it is not an image
    /// </summary>
    public static string? GetContentType(ReadOnlySpan<byte> bytes) =>
        bytes is [0x89, (byte)'P', (byte)'N', (byte)'G', ..] ? "image/png"
        : bytes is [0xFF, 0xD8, 0xFF, ..] ? "image/jpeg"
        : bytes.StartsWith("GIF8"u8) ? "image/gif"
        : bytes.StartsWith("RIFF"u8) && bytes.Length > 12 && bytes[8..].StartsWith("WEBP"u8) ? "image/webp"
        : bytes.StartsWith("BM"u8) ? "image/bmp"
        : bytes.StartsWith("<svg"u8) || bytes.StartsWith("<?xml"u8) ? "image/svg+xml"
        : null;

    // Files of the app itself have addresses like images/anna.png
    private static bool IsAddress(string text) =>
        text.Length > 0
        && (IsData(text)
            ? text.StartsWith("data:image/", StringComparison.OrdinalIgnoreCase)
            : IsWebAddress(text) || (!text.Contains(':') && !text.Contains(' ') && (text.Contains('/') || text.Contains('.'))));
}
