using Microsoft.AspNetCore.Components;

namespace DvlSql.Orm.Front.Components;

/// <summary>
/// Addresses of the pages for signing in, relative to the base address of the app
/// </summary>
internal static class AuthorizationUrl
{
    public const string LoginPage = "login";
    public const string RegisterPage = "register";
    public const string LogoutPage = "logout";
    public const string ForgotPasswordPage = "forgot-password";
    public const string ResetPasswordPage = "reset-password";
    public const string UsersPage = "users";

    private static readonly string[] Pages = [LoginPage, RegisterPage, LogoutPage, ForgotPasswordPage, ResetPasswordPage];

    public static string Login(string? returnUrl) => WithReturnUrl(LoginPage, returnUrl);

    public static string Register(string? returnUrl) => WithReturnUrl(RegisterPage, returnUrl);

    /// <summary>
    /// Where to go after signing in: the current page, unless it is one of these pages itself
    /// </summary>
    public static string GetCurrent(NavigationManager navigation)
    {
        string url = navigation.ToBaseRelativePath(navigation.Uri);
        return Pages.Contains(url.Split('?', '#')[0].TrimEnd('/'), StringComparer.OrdinalIgnoreCase) ? string.Empty : url;
    }

    private static string WithReturnUrl(string page, string? returnUrl) =>
        string.IsNullOrEmpty(returnUrl) ? page : $"{page}?returnUrl={Uri.EscapeDataString(returnUrl)}";
}
