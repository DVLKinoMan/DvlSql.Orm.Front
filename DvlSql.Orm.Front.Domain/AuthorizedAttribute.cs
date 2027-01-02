namespace DvlSql.Orm.Front.Domain;

/// <summary>
/// Roles that the API requires by default
/// </summary>
public static class DvlRoles
{
    public const string Viewing = "Viewing";
    public const string Adding = "Adding";
    public const string Editing = "Editing";
    public const string Deleting = "Deleting";

    /// <summary>
    /// Manages users and their roles
    /// </summary>
    public const string Admin = "Admin";
}

/// <summary>
/// The controller of the model requires roles, so actions which the user has no role for are not shown.
/// Only the API protects the data, this keeps the pages from offering what it would refuse.
/// Use the same roles as in the controller: several are separated by commas and any of them is enough,
/// null means that everyone can do it
/// </summary>
[AttributeUsage(AttributeTargets.Class)]
public class AuthorizedAttribute : Attribute
{
    public string? ViewRoles { get; set; } = DvlRoles.Viewing;
    public string? AddRoles { get; set; } = DvlRoles.Adding;
    public string? EditRoles { get; set; } = DvlRoles.Editing;
    public string? DeleteRoles { get; set; } = DvlRoles.Deleting;
}
