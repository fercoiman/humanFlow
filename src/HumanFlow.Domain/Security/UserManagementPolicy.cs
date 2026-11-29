namespace HumanFlow.Domain.Security;

/// <summary>Usuario que ejecuta la acción de administración.</summary>
public sealed record UserActor(string UserId, Guid TenantId, bool IsGlobalAdmin, bool IsTenantAdmin);

/// <summary>Estado actual del usuario administrado.</summary>
public sealed record ManagedUser(string UserId, Guid TenantId, bool IsGlobalAdmin, bool IsTenantAdmin, bool IsArchived);

/// <summary>Estado resultante que se quiere aplicar al usuario administrado.</summary>
public sealed record UserChange(bool WillBeTenantAdmin, bool WillBeGlobalAdmin, bool WillBeArchived);

/// <summary>
/// Reglas de administración de usuarios. El global admin gestiona todos los tenants;
/// el tenant admin solo su propio tenant y nunca a global admins.
/// </summary>
public static class UserManagementPolicy
{
    public static bool CanAccessUsersAdmin(UserActor actor)
        => actor.IsGlobalAdmin || actor.IsTenantAdmin;

    public static bool CanManage(UserActor actor, ManagedUser target)
        => actor.IsGlobalAdmin
        || (actor.IsTenantAdmin && target.TenantId == actor.TenantId && !target.IsGlobalAdmin);

    public static bool CanCreateIn(UserActor actor, Guid tenantId)
        => actor.IsGlobalAdmin || (actor.IsTenantAdmin && tenantId == actor.TenantId);

    public static bool CanGrantGlobalAdmin(UserActor actor) => actor.IsGlobalAdmin;

    /// <summary>
    /// Valida un cambio sobre un usuario existente. Devuelve el mensaje de error o null si es válido.
    /// <paramref name="otherActiveTenantAdmins"/> = admins activos del tenant del usuario, sin contarlo a él.
    /// </summary>
    public static string? ValidateChange(UserActor actor, ManagedUser target, UserChange change, int otherActiveTenantAdmins)
    {
        if (!CanManage(actor, target))
            return "No tiene permisos para administrar este usuario.";

        if (change.WillBeGlobalAdmin && !target.IsGlobalAdmin && !CanGrantGlobalAdmin(actor))
            return "Solo un administrador global puede otorgar el rol de administrador global.";

        var isSelf = actor.UserId == target.UserId;
        if (isSelf && change.WillBeArchived)
            return "No puede archivar su propio usuario.";
        if (isSelf && target.IsTenantAdmin && !change.WillBeTenantAdmin)
            return "No puede quitarse su propio rol de administrador del tenant.";
        if (isSelf && target.IsGlobalAdmin && !change.WillBeGlobalAdmin)
            return "No puede quitarse su propio rol de administrador global.";

        var losesTenantAdmin = target.IsTenantAdmin && !target.IsArchived
                            && (!change.WillBeTenantAdmin || change.WillBeArchived);
        if (losesTenantAdmin && otherActiveTenantAdmins == 0)
            return "El tenant debe conservar al menos un administrador activo.";

        return null;
    }
}
