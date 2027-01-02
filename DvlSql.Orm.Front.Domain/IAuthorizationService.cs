namespace DvlSql.Orm.Front.Domain;

public record LoginRequest(string UserName, string Password);

public record RegisterRequest(string UserName, string Email, string Password);

public record ForgotPasswordRequest(string Email);

public record ResetPasswordRequest(string Token, string NewPassword);

public record LoginResponse(string AccessToken, DateTime ExpiresAtUtc);

/// <summary>
/// The "auth" endpoints of Dvali.Orm.Authorization. To sign in, use DvlAuthenticationStateProvider, which keeps the token
/// </summary>
public interface IAuthorizationService
{
    [Post("/register")]
    Task RegisterAsync([Body] RegisterRequest request);

    [Post("/login")]
    Task<LoginResponse> LoginAsync([Body] LoginRequest request);

    /// <summary>
    /// Emails a link for a new password. The answer is the same when nobody has the address
    /// </summary>
    [Post("/forgot-password")]
    Task ForgotPasswordAsync([Body] ForgotPasswordRequest request);

    /// <param name="request">With the token from the emailed link</param>
    [Post("/reset-password")]
    Task ResetPasswordAsync([Body] ResetPasswordRequest request);
}
