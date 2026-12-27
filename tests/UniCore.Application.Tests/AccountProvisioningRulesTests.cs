using UniCore.Application.Authentication;

namespace UniCore.Application.Tests;

public sealed class AccountProvisioningRulesTests
{
    [Theory]
    [InlineData("Admin")]
    [InlineData("Teacher")]
    public void ValidStaffRolesAreAllowed(string role)
        => AccountProvisioningRules.Validate("Demo User", "demo@example.com", "Example!Pass123", role, null);

    [Fact]
    public void LinkedStudentRoleIsAllowed()
        => AccountProvisioningRules.Validate("Demo User", "demo@example.com", "Example!Pass123", "Student", Guid.NewGuid());

    [Theory]
    [InlineData("SuperAdmin")]
    [InlineData("Unknown")]
    [InlineData("admin")]
    [InlineData("Admin,Teacher")]
    public void UnapprovedRolesAreRejected(string role)
        => Assert.Throws<ArgumentException>(() => AccountProvisioningRules.Validate(
            "Demo User", "demo@example.com", "Example!Pass123", role, null));

    [Fact]
    public void StudentRequiresRecord()
        => Assert.Throws<ArgumentException>(() => AccountProvisioningRules.Validate(
            "Demo User", "demo@example.com", "Example!Pass123", "Student", null));

    [Fact]
    public void StaffCannotLinkStudentRecord()
        => Assert.Throws<ArgumentException>(() => AccountProvisioningRules.Validate(
            "Demo User", "demo@example.com", "Example!Pass123", "Admin", Guid.NewGuid()));

    [Theory]
    [InlineData("Invalid email", "Example!Pass123")]
    [InlineData("demo@example.com", "short")]
    public void InvalidCredentialsAreRejected(string email, string password)
        => Assert.Throws<ArgumentException>(() => AccountProvisioningRules.Validate(
            "Demo User", email, password, "Teacher", null));
}
