using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.JSInterop;

namespace DvlSql.Orm.Front;

/// <summary>
/// Signs users in and out, and tells who is signed in. The token is kept in the local storage of the browser,
/// so the user stays signed in after a refresh and in new tabs until the token expires
/// </summary>
public class DvlAuthenticationStateProvider(IAuthorizationService service, IJSRuntime js) : AuthenticationStateProvider
{
    private const string StorageKey = "dvl-authorization";

    private static readonly ClaimsPrincipal Anonymous = new(new ClaimsIdentity());

    private Task<Session?>? _session;

    /// <summary>
    /// The API didn't accept the token anymore, and the user didn't sign in again yet
    /// </summary>
    public bool IsSessionExpired { get; private set; }

    /// <summary>
    /// A request failed, because the session has ended. It is the moment to ask for the password again
    /// </summary>
    public event Action? SessionExpired;

    public override async Task<AuthenticationState> GetAuthenticationStateAsync() => new((await GetSessionAsync())?.User ?? Anonymous);

    /// <exception cref="ApiException">The user name or password is wrong</exception>
    public async Task LoginAsync(string userName, string password)
    {
        var response = await service.LoginAsync(new LoginRequest(userName, password));
        var session = Session.Create(response.AccessToken);

        IsSessionExpired = false;
        await SetSessionAsync(session);
    }

    public Task LogoutAsync()
    {
        IsSessionExpired = false;
        return SetSessionAsync(null);
    }

    internal async Task<string?> GetTokenAsync()
    {
        var session = await GetSessionAsync();
        if (session == null || session.ExpiresAt > DateTimeOffset.UtcNow)
            return session?.Token;

        await ExpireAsync(session.Token);
        return null;
    }

    /// <summary>
    /// Called when the API answers with 401
    /// </summary>
    /// <param name="token">Token of the request, it can be older than the current one</param>
    internal async Task ExpireAsync(string? token)
    {
        if (token != null)
        {
            if ((await GetSessionAsync())?.Token != token)
                return;

            IsSessionExpired = true;
            await SetSessionAsync(null);
        }

        if (IsSessionExpired)
            SessionExpired?.Invoke();
    }

    private Task<Session?> GetSessionAsync() => _session ??= LoadSessionAsync();

    private async Task SetSessionAsync(Session? session)
    {
        _session = Task.FromResult(session);
        try
        {
            if (session == null)
                await js.InvokeVoidAsync("localStorage.removeItem", StorageKey);
            else
                await js.InvokeVoidAsync("localStorage.setItem", StorageKey,
                    JsonSerializer.Serialize(new StoredSession(session.Token, session.ExpiresAt)));
        }
        catch (JSException)
        {
            // The browser doesn't allow to store anything, then the session ends with a refresh
        }

        NotifyAuthenticationStateChanged(GetAuthenticationStateAsync());
    }

    private async Task<Session?> LoadSessionAsync()
    {
        try
        {
            string? json = await js.InvokeAsync<string?>("localStorage.getItem", StorageKey);
            return json != null && JsonSerializer.Deserialize<StoredSession>(json) is { } stored
                                && stored.ExpiresAt > DateTimeOffset.UtcNow
                ? Session.Create(stored.Token) with { ExpiresAt = stored.ExpiresAt }
                : null;
        }
        catch (Exception e) when (e is JSException or JsonException or FormatException or InvalidOperationException
                                      or KeyNotFoundException or ArgumentNullException)
        {
            // Storage is not available, or something else is written there
            return null;
        }
    }

    private record StoredSession(string Token, DateTimeOffset ExpiresAt);

    private record Session(string Token, ClaimsPrincipal User, DateTimeOffset ExpiresAt)
    {
        private const string NameClaim = "unique_name";
        private const string RoleClaim = "role";

        /// <summary>
        /// Reads the user from the token. The signature is not checked, only the API can do that
        /// </summary>
        public static Session Create(string token)
        {
            string payload = token.Split('.') is [_, var middle, _]
                ? middle.Replace('-', '+').Replace('_', '/')
                : throw new FormatException("The token is not a JWT");
            using var json = JsonDocument.Parse(
                Encoding.UTF8.GetString(Convert.FromBase64String(payload.PadRight((payload.Length + 3) / 4 * 4, '='))));
            var root = json.RootElement;

            List<Claim> claims = [new(ClaimTypes.NameIdentifier, root.GetProperty("sub").GetString()!)];
            claims.Add(new Claim(NameClaim, root.GetProperty(NameClaim).GetString()!));
            // One role is a text, several are an array
            if (root.TryGetProperty(RoleClaim, out var roles))
                claims.AddRange((roles.ValueKind == JsonValueKind.Array ? roles.EnumerateArray().ToList() : [roles])
                    .Select(role => new Claim(RoleClaim, role.GetString()!)));

            // The clock of this computer can be wrong, so only the lifetime is taken from the token
            var lifetime = TimeSpan.FromSeconds(root.GetProperty("exp").GetInt64() - root.GetProperty("iat").GetInt64());

            return new Session(token, new ClaimsPrincipal(new ClaimsIdentity(claims, "Bearer", NameClaim, RoleClaim)),
                DateTimeOffset.UtcNow + lifetime);
        }
    }
}
