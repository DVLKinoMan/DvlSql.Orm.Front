using System.ComponentModel.DataAnnotations;

namespace DvlSql.Orm.Front.Components;

// The rules are the same as in the API

internal class LoginModel
{
    [Required(ErrorMessage = "Enter your user name")]
    public string UserName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Enter your password")]
    public string Password { get; set; } = string.Empty;
}

internal class NewPasswordModel
{
    public const string Rule = "The password must have 8 to 128 characters";

    [Required(ErrorMessage = "Choose a password")]
    [StringLength(128, MinimumLength = 8, ErrorMessage = Rule)]
    public string Password { get; set; } = string.Empty;

    [Required(ErrorMessage = "Repeat the password")]
    [Compare(nameof(Password), ErrorMessage = "The passwords are different")]
    public string RepeatedPassword { get; set; } = string.Empty;
}

internal class RegisterModel : NewPasswordModel
{
    [Required(ErrorMessage = "Choose a user name")]
    [StringLength(100, MinimumLength = 3, ErrorMessage = "The user name must have 3 to 100 characters")]
    [RegularExpression(@"^[\p{L}\p{N}._@+\-]+$", ErrorMessage = "Use only letters, digits and the characters . _ @ + -")]
    public string UserName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Enter your email address")]
    [EmailAddress(ErrorMessage = "This is not an email address")]
    public string Email { get; set; } = string.Empty;
}

internal class EmailModel
{
    [Required(ErrorMessage = "Enter your email address")]
    [EmailAddress(ErrorMessage = "This is not an email address")]
    public string Email { get; set; } = string.Empty;
}
