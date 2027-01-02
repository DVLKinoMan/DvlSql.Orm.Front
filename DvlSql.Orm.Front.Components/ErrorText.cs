using System.Net;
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
            return exception switch
            {
                ApiException { StatusCode: HttpStatusCode.Unauthorized } => "You are not signed in, or your session has ended. Sign in and try again.",
                ApiException { StatusCode: HttpStatusCode.Forbidden } => "Your account doesn't have permission to do this.",
                _ => exception.Message
            };

        try
        {
            using var json = JsonDocument.Parse(content);
            if (json.RootElement.TryGetProperty("errors", out var errors))
                return string.Join(" ", errors.EnumerateObject()
                    .SelectMany(e => e.Value.EnumerateArray())
                    .Select(e => e.GetString()));
            if (json.RootElement.TryGetProperty("title", out var title) && title.GetString() is { Length: > 0 } text)
                return text;
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException)
        {
            // Not a validation response, for example a page with the stack trace
        }

        string line = content.Split('\n')[0].Trim();
        return $"{exception.Message} {(line.Length > MaxLength ? $"{line[..MaxLength]}…" : line)}";
    }
}
