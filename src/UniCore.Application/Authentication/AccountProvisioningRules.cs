using System.Net.Mail;

namespace UniCore.Application.Authentication;

public static class AccountProvisioningRules
{
    public static IReadOnlyList<string> CreatableRoles { get; } =
        Array.AsReadOnly(new[] { SystemRoles.Admin, SystemRoles.Teacher, SystemRoles.Student });

    public static void Validate(string? displayName, string? email, string? password,
        string? role, Guid? studentId)
    {
        if (string.IsNullOrWhiteSpace(displayName) || displayName.Trim().Length > 200)
            throw new ArgumentException("Enter a display name of 1–200 characters.", nameof(displayName));
        var address = email?.Trim();
        if (string.IsNullOrWhiteSpace(address) || address.Length > 256 ||
            !MailAddress.TryCreate(address, out var parsed) ||
            !string.Equals(parsed.Address, address, StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Enter a valid email address.", nameof(email));
        if (password is null || password.Length is < 12 or > 128)
            throw new ArgumentException("Password must contain 12–128 characters.", nameof(password));
        if (role is null || !CreatableRoles.Contains(role, StringComparer.Ordinal))
            throw new ArgumentException("Select an approved role.", nameof(role));
        if (role == SystemRoles.Student && (!studentId.HasValue || studentId == Guid.Empty))
            throw new ArgumentException("Select an unlinked student record.", nameof(studentId));
        if (role != SystemRoles.Student && studentId.HasValue)
            throw new ArgumentException("Only a student account can be linked to a student record.", nameof(studentId));
    }
}
