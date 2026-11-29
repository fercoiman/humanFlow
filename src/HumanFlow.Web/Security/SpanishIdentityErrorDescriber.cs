using Microsoft.AspNetCore.Identity;

namespace HumanFlow.Web.Security;

/// <summary>Mensajes de error de ASP.NET Identity en español.</summary>
public sealed class SpanishIdentityErrorDescriber : IdentityErrorDescriber
{
    public override IdentityError DefaultError() => E(nameof(DefaultError), "Ocurrió un error desconocido.");
    public override IdentityError ConcurrencyFailure() => E(nameof(ConcurrencyFailure), "El registro fue modificado por otro usuario. Recargue e intente nuevamente.");
    public override IdentityError PasswordMismatch() => E(nameof(PasswordMismatch), "La contraseña es incorrecta.");
    public override IdentityError InvalidToken() => E(nameof(InvalidToken), "El código o enlace no es válido o expiró.");
    public override IdentityError RecoveryCodeRedemptionFailed() => E(nameof(RecoveryCodeRedemptionFailed), "El código de recuperación no es válido.");
    public override IdentityError LoginAlreadyAssociated() => E(nameof(LoginAlreadyAssociated), "Ya existe un usuario asociado a este inicio de sesión externo.");
    public override IdentityError InvalidUserName(string? userName) => E(nameof(InvalidUserName), $"El nombre de usuario '{userName}' no es válido.");
    public override IdentityError InvalidEmail(string? email) => E(nameof(InvalidEmail), $"El email '{email}' no es válido.");
    public override IdentityError DuplicateUserName(string userName) => E(nameof(DuplicateUserName), $"Ya existe un usuario con el nombre '{userName}'.");
    public override IdentityError DuplicateEmail(string email) => E(nameof(DuplicateEmail), $"Ya existe un usuario con el email '{email}'.");
    public override IdentityError InvalidRoleName(string? role) => E(nameof(InvalidRoleName), $"El nombre de rol '{role}' no es válido.");
    public override IdentityError DuplicateRoleName(string role) => E(nameof(DuplicateRoleName), $"El rol '{role}' ya existe.");
    public override IdentityError UserAlreadyHasPassword() => E(nameof(UserAlreadyHasPassword), "El usuario ya tiene una contraseña.");
    public override IdentityError UserLockoutNotEnabled() => E(nameof(UserLockoutNotEnabled), "El bloqueo no está habilitado para este usuario.");
    public override IdentityError UserAlreadyInRole(string role) => E(nameof(UserAlreadyInRole), $"El usuario ya tiene el rol '{role}'.");
    public override IdentityError UserNotInRole(string role) => E(nameof(UserNotInRole), $"El usuario no tiene el rol '{role}'.");
    public override IdentityError PasswordTooShort(int length) => E(nameof(PasswordTooShort), $"La contraseña debe tener al menos {length} caracteres.");
    public override IdentityError PasswordRequiresUniqueChars(int uniqueChars) => E(nameof(PasswordRequiresUniqueChars), $"La contraseña debe tener al menos {uniqueChars} caracteres distintos.");
    public override IdentityError PasswordRequiresNonAlphanumeric() => E(nameof(PasswordRequiresNonAlphanumeric), "La contraseña debe incluir al menos un carácter no alfanumérico (por ejemplo !, @ o #).");
    public override IdentityError PasswordRequiresDigit() => E(nameof(PasswordRequiresDigit), "La contraseña debe incluir al menos un número (0-9).");
    public override IdentityError PasswordRequiresLower() => E(nameof(PasswordRequiresLower), "La contraseña debe incluir al menos una minúscula (a-z).");
    public override IdentityError PasswordRequiresUpper() => E(nameof(PasswordRequiresUpper), "La contraseña debe incluir al menos una mayúscula (A-Z).");

    private static IdentityError E(string code, string description) => new() { Code = code, Description = description };
}
