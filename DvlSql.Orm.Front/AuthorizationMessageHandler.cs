using System.Net;
using System.Net.Http.Headers;

namespace DvlSql.Orm.Front;

/// <summary>
/// Sends the token of the signed-in user with every request
/// </summary>
internal class AuthorizationMessageHandler(DvlAuthenticationStateProvider authentication, HttpMessageHandler innerHandler)
    : DelegatingHandler(innerHandler)
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        string? token = await authentication.GetTokenAsync();
        if (token != null)
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var response = await base.SendAsync(request, cancellationToken);
        if (response.StatusCode == HttpStatusCode.Unauthorized)
            await authentication.ExpireAsync(token);

        return response;
    }
}
