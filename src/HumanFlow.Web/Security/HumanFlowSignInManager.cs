using System.Security.Claims;
using HumanFlow.Web.Data;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace HumanFlow.Web.Security;

/// <summary>Bloquea el inicio de sesión y la validación de cookies de usuarios archivados.</summary>
public sealed class HumanFlowSignInManager(
        UserManager<ApplicationUser> userManager,
        IHttpContextAccessor contextAccessor,
        IUserClaimsPrincipalFactory<ApplicationUser> claimsFactory,
        IOptions<IdentityOptions> optionsAccessor,
        ILogger<SignInManager<ApplicationUser>> logger,
        IAuthenticationSchemeProvider schemes,
        IUserConfirmation<ApplicationUser> confirmation,
        ApplicationDbContext db)
    : SignInManager<ApplicationUser>(userManager, contextAccessor, claimsFactory, optionsAccessor, logger, schemes, confirmation)
{
    /// <summary>Usuario habilitado: no archivado y con su tenant activo (el admin global no depende del tenant).</summary>
    private async Task<bool> IsEnabledAsync(ApplicationUser user)
        => !user.IsArchived && (user.IsGlobalAdmin || await UserAccess.TenantAllowsAccessAsync(db, user.TenantId));

    public override async Task<bool> CanSignInAsync(ApplicationUser user)
        => await IsEnabledAsync(user) && await base.CanSignInAsync(user);

    public override async Task<ApplicationUser?> ValidateSecurityStampAsync(ClaimsPrincipal? principal)
    {
        var user = await base.ValidateSecurityStampAsync(principal);
        return user is not null && await IsEnabledAsync(user) ? user : null;
    }
}
