using DvlSql.Orm.Front.Domain;

namespace DvlSql.Orm.Front.Components;

/// <summary>
/// Addresses of <see cref="EntityPage"/>, relative to the base address of the app
/// </summary>
internal static class EntityPageUrl
{
    public static string View(ModelMetadata metadata, object id, string? returnUrl, bool canEdit)
    {
        string url = WithReturnUrl($"{GetName(metadata)}/view/{Uri.EscapeDataString(id.ToString()!)}", returnUrl);
        return canEdit ? url : $"{url}{(url.Contains('?') ? '&' : '?')}editable=false";
    }

    public static string Edit(ModelMetadata metadata, object id, string? returnUrl) =>
        WithReturnUrl($"{GetName(metadata)}/edit/{Uri.EscapeDataString(id.ToString()!)}", returnUrl);

    public static string Add(ModelMetadata metadata, string? returnUrl) =>
        WithReturnUrl($"{GetName(metadata)}/add", returnUrl);

    /// <summary>
    /// The address comes from the query string, so anything leading to another site is not accepted
    /// </summary>
    public static string GetSafeReturnUrl(string? returnUrl) =>
        returnUrl is { Length: > 0 }
        && returnUrl[0] is not ('/' or '\\')
        && !returnUrl.Contains(':')
        && Uri.IsWellFormedUriString(returnUrl, UriKind.Relative)
            ? returnUrl
            : string.Empty;

    private static string GetName(ModelMetadata metadata) => metadata.SingularName.ToLowerInvariant();

    private static string WithReturnUrl(string url, string? returnUrl) =>
        string.IsNullOrEmpty(returnUrl) ? url : $"{url}?returnUrl={Uri.EscapeDataString(returnUrl)}";
}
