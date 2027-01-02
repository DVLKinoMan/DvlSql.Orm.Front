using System.Reflection;
using System.Security.Claims;
using DvlSql.Orm.Front.Domain;

namespace DvlSql.Orm.Front.Components;

/// <summary>
/// What the user has roles for. Models without [Authorized] are open to everyone
/// </summary>
internal static class UserAccess
{
    public static bool IsSignedIn(this ClaimsPrincipal user) => user.Identity?.IsAuthenticated == true;

    public static bool CanView(this ClaimsPrincipal user, Type model) => user.IsInAny(GetRoles(model)?.ViewRoles);

    public static bool CanAdd(this ClaimsPrincipal user, Type model) => user.IsInAny(GetRoles(model)?.AddRoles);

    public static bool CanEdit(this ClaimsPrincipal user, Type model) => user.IsInAny(GetRoles(model)?.EditRoles);

    public static bool CanDelete(this ClaimsPrincipal user, Type model) => user.IsInAny(GetRoles(model)?.DeleteRoles);

    /// <summary>
    /// Null when the user can't edit the model. Included models are saved with their own services,
    /// so their properties stay only when the user can edit those models too
    /// </summary>
    public static ActionMetadata? LimitEditing(this ClaimsPrincipal user, Type model, ActionMetadata? editing) =>
        user.CanEdit(model)
            ? editing?.Limit(f => f.Parents.Count == 0 || user.CanEdit(f.Property.ReflectedType!))
            : null;

    private static AuthorizedAttribute? GetRoles(Type model) => model.GetCustomAttribute<AuthorizedAttribute>();

    private static bool IsInAny(this ClaimsPrincipal user, string? roles) =>
        roles == null
        || roles.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).Any(user.IsInRole);
}
