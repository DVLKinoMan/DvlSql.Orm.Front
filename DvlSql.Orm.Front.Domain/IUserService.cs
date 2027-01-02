namespace DvlSql.Orm.Front.Domain;

[Authorized(ViewRoles = DvlRoles.Admin, AddRoles = DvlRoles.Admin, EditRoles = DvlRoles.Admin, DeleteRoles = DvlRoles.Admin)]
[Deletable]
public class UserModel : DvlSqlEntityBase<int>
{
    [Select(DisplayName = "User name")]
    [Filter(DvlFilterType.PatternString, displayName: "User name")]
    public string UserName { get; set; } = string.Empty;

    [Select]
    [Filter(DvlFilterType.PatternString)]
    public string Email { get; set; } = string.Empty;

    public List<string> Roles { get; set; } = [];

    // Not a column of the API, so it can't be sorted
    [Select(DisplayName = "Roles")]
    public string RoleNames => string.Join(", ", Roles);

    [Select(DisplayName = "Registered (UTC)")]
    [Filter(DvlFilterType.Range, displayName: "Registered (UTC)")]
    public DateTime CreatedAtUtc { get; set; }
}

/// <summary>
/// Users of the app, only for administrators. Users register themselves, so the API has only the list and deleting
/// </summary>
public interface IUserService : IDvlService<UserModel, int>
{
    /// <summary>
    /// The user gets the role with the next login
    /// </summary>
    [Post("/{userName}/roles")]
    Task AddRoleAsync(string userName, [Body] AddRoleRequest request);

    /// <summary>
    /// The user loses the role with the next login
    /// </summary>
    [Delete("/{userName}/roles")]
    Task RemoveRoleAsync(string userName, [Query] string role);
}

public record AddRoleRequest(string Role);
