using Xunit;

using Beacon.Domain.Accounts.Administration;
using Beacon.Domain.Accounts.Lifecycle;

namespace Beacon.Domain.Tests.Accounts.Administration;

public sealed class AccountAuthorityTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.UnixEpoch;
    private static readonly AccountAuthority Root = new(AccountRole.Root, true);
    private static readonly AccountAuthority Admin = new(AccountRole.Admin, true);
    private static readonly AccountAuthority User = new(AccountRole.User, true);
    private readonly AccountLifecycle _actor = new();

    [Theory]
    [InlineData(AccountRole.User, AccountRole.User, false)]
    [InlineData(AccountRole.User, AccountRole.Admin, false)]
    [InlineData(AccountRole.User, AccountRole.Root, false)]
    [InlineData(AccountRole.Admin, AccountRole.User, true)]
    [InlineData(AccountRole.Admin, AccountRole.Admin, false)]
    [InlineData(AccountRole.Admin, AccountRole.Root, false)]
    [InlineData(AccountRole.Root, AccountRole.User, true)]
    [InlineData(AccountRole.Root, AccountRole.Admin, true)]
    [InlineData(AccountRole.Root, AccountRole.Root, false)]
    public void Interventions_RequireStrictlyLowerRole(AccountRole role, AccountRole target, bool outranks)
    {
        var authority = new AccountAuthority(role, true);
        foreach (var action in Enum.GetValues<AccountIntervention>())
        {
            var rootOnly = action is AccountIntervention.ReplaceEmail or AccountIntervention.DisableAdvancedProtection;
            var expected = outranks && (!rootOnly || role == AccountRole.Root);
            Assert.Equal(expected, authority.AllowsIntervention(_actor, Now, target, action));
        }
    }

    [Theory]
    [InlineData(InstanceOperation.ViewServiceStatus, true)]
    [InlineData(InstanceOperation.CreateAccount, true)]
    [InlineData(InstanceOperation.ReviewRegistration, true)]
    [InlineData(InstanceOperation.ManageRegistrationQuestions, true)]
    [InlineData(InstanceOperation.ManageInvitations, true)]
    [InlineData(InstanceOperation.ManageReservedIds, true)]
    [InlineData(InstanceOperation.ManageEmailDomains, true)]
    [InlineData(InstanceOperation.PreviewEmailTemplates, true)]
    [InlineData(InstanceOperation.SendNotifications, true)]
    [InlineData(InstanceOperation.PublishAnnouncements, true)]
    [InlineData(InstanceOperation.ManageMaintenance, true)]
    [InlineData(InstanceOperation.SearchAdministrativeAudit, true)]
    [InlineData(InstanceOperation.ConfigureRegistration, false)]
    [InlineData(InstanceOperation.ConfigureInvitationPolicy, false)]
    [InlineData(InstanceOperation.ConfigureIdentityPolicy, false)]
    [InlineData(InstanceOperation.EditEmailTemplates, false)]
    [InlineData(InstanceOperation.SendTestEmail, false)]
    [InlineData(InstanceOperation.ConfigureVerificationCodes, false)]
    [InlineData(InstanceOperation.ConfigureSecurity, false)]
    [InlineData(InstanceOperation.ConfigureSessions, false)]
    [InlineData(InstanceOperation.ConfigureDeletion, false)]
    [InlineData(InstanceOperation.ConfigureRetention, false)]
    public void InstanceOperations_RespectRoleAndLifecycle(InstanceOperation operation, bool adminAllowed)
    {
        Assert.False(User.AllowsInstanceOperation(_actor, Now, operation));
        Assert.Equal(adminAllowed, Admin.AllowsInstanceOperation(_actor, Now, operation));
        Assert.True(Root.AllowsInstanceOperation(_actor, Now, operation));
        _actor.Suspend(Now);
        Assert.False(Root.AllowsInstanceOperation(_actor, Now, operation));
    }

    [Theory]
    [InlineData(InstanceOperation.ClearAuditLogs)]
    [InlineData((InstanceOperation)999)]
    public void RestrictedOrUnknownOperations_DenyAllApplicationRoles(InstanceOperation operation)
    {
        Assert.False(Root.AllowsInstanceOperation(_actor, Now, operation));
        Assert.False(Admin.AllowsInstanceOperation(_actor, Now, operation));
        Assert.False(User.AllowsInstanceOperation(_actor, Now, operation));
    }

    [Fact]
    public void UnknownValues_GrantNoAuthority()
    {
        Assert.False(Root.AllowsIntervention(_actor, Now, AccountRole.User, (AccountIntervention)999));
        Assert.False(Root.AllowsIntervention(_actor, Now, (AccountRole)999, AccountIntervention.InspectAccount));
        Assert.False(new AccountAuthority((AccountRole)999, true).CanAdminister(_actor, Now));
        Assert.False(User.CanChangeRoleFromConsole((AccountRole)999));
    }

    [Fact]
    public void MissingTwoFactor_BlocksAdministrativeAccess()
    {
        var unenrolled = Root with { TwoFactorEnabled = false };
        Assert.False(unenrolled.CanAdminister(_actor, Now));
        Assert.False(unenrolled.AllowsIntervention(_actor, Now, AccountRole.User, AccountIntervention.ResetPassword));
        Assert.False(unenrolled.CanChangeRole(_actor, Now, User, AccountRole.Admin));
    }

    [Fact]
    public void Suspension_BlocksAuthorityUntilExpiry()
    {
        var end = Now.AddHours(1);
        _actor.Suspend(Now, end);
        Assert.False(Root.AllowsIntervention(_actor, Now, AccountRole.User, AccountIntervention.DeleteAccount));
        Assert.False(Root.CanChangeRole(_actor, Now, Admin, AccountRole.User));
        Assert.False(Admin.CanResign(_actor, Now));
        Assert.True(Root.CanAdminister(_actor, end));
    }

    [Fact]
    public void RetainedRole_DoesNotOverrideLifecycle()
    {
        var id = Guid.NewGuid();
        _actor.RequestDeletion(id, Now, TimeSpan.FromDays(7));
        Assert.False(Root.CanAdminister(_actor, Now));
        _actor.CancelDeletion(id, Now);
        _actor.Memorialize(false);
        Assert.False(Root.CanAdminister(_actor, Now));
        _actor.RevokeMemorialStatus();
        _actor.Ban(Now);
        Assert.False(Root.CanAdminister(_actor, Now));
        _actor.DeleteImmediately();
        Assert.False(Root.CanAdminister(_actor, Now));
    }

    [Fact]
    public void Root_CanGrantAndRevokeAdminMembershipOnly()
    {
        Assert.True(Root.CanChangeRole(_actor, Now, User, AccountRole.Admin));
        Assert.True(Root.CanChangeRole(_actor, Now, Admin, AccountRole.User));
        Assert.False(Root.CanChangeRole(_actor, Now, Admin, AccountRole.Admin));
        Assert.False(Admin.CanChangeRole(_actor, Now, User, AccountRole.Admin));
        Assert.False(Admin.CanChangeRole(_actor, Now, Admin, AccountRole.User));
        Assert.False(User.CanChangeRole(_actor, Now, Admin, AccountRole.User));
    }

    [Fact]
    public void RootMembership_RequiresConsole()
    {
        Assert.False(Root.CanChangeRole(_actor, Now, Admin, AccountRole.Root));
        Assert.False(Root.CanChangeRole(_actor, Now, Root, AccountRole.Admin));
        Assert.True(Admin.CanChangeRoleFromConsole(AccountRole.Root));
        Assert.True(User.CanChangeRoleFromConsole(AccountRole.Root));
        Assert.True(Root.CanChangeRoleFromConsole(AccountRole.Admin));
        Assert.True(Root.CanChangeRoleFromConsole(AccountRole.User));
        Assert.False(Root.CanChangeRoleFromConsole(AccountRole.Root));
    }

    [Fact]
    public void Promotion_RequiresTargetTwoFactorEvenFromConsole()
    {
        var unenrolled = User with { TwoFactorEnabled = false };
        Assert.False(Root.CanChangeRole(_actor, Now, unenrolled, AccountRole.Admin));
        Assert.False(unenrolled.CanChangeRoleFromConsole(AccountRole.Admin));
        Assert.False(unenrolled.CanChangeRoleFromConsole(AccountRole.Root));
        Assert.True(Root.CanChangeRole(_actor, Now, Admin with { TwoFactorEnabled = false }, AccountRole.User));
    }

    [Fact]
    public void SelfServiceResignation_OnlyAvailableToAdmin()
    {
        Assert.True(Admin.CanResign(_actor, Now));
        Assert.False(Root.CanResign(_actor, Now));
        Assert.False(User.CanResign(_actor, Now));
    }
}
