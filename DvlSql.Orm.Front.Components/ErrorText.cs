using System.Text.Json;
using Refit;

namespace DvlSql.Orm.Front.Components;

internal static class ErrorText
{
    private const int MaxLength = 300;

    /// <summary>
    /// The API explains in the body of the response what is wrong, show that instead of only the status code
    /// </summary>
    public static string Get(Exception exception)
    {
        if (exception is not ApiException { Content: { Length: > 0 } content })
            return exception.Message;

        try
        {
            using var json = JsonDocument.Parse(content);
            if (json.RootElement.TryGetProperty("errors", out var errors))
                return string.Join(" ", errors.EnumerateObject()
                    .SelectMany(e => e.Value.EnumerateArray())
                    .Select(e => e.GetString()));
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException)
        {
            // Not a validation response, for example a page with the stack trace
        }

        string line = content.Split('\n')[0].Trim();
        return $"{exception.Message} {(line.Length > MaxLength ? $"{line[..MaxLength]}…" : line)}";
    }
}
