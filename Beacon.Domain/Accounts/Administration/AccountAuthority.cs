using Beacon.Domain.Accounts.Lifecycle;

namespace Beacon.Domain.Accounts.Administration;

public sealed record AccountAuthority(AccountRole Role, bool TwoFactorEnabled)
{
    public bool CanAdminister(AccountLifecycle lifecycle, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(lifecycle);
        return lifecycle.Allows(AccountOperation.Administer, now)
            && Role is AccountRole.Admin or AccountRole.Root
            && TwoFactorEnabled;
    }

    public bool AllowsInstanceOperation(AccountLifecycle lifecycle, DateTimeOffset now, InstanceOperation operation)
    {
        if (!CanAdminister(lifecycle, now))
        {
            return false;
        }

        return operation switch
        {
            InstanceOperation.ViewServiceStatus or InstanceOperation.CreateAccount or
            InstanceOperation.ReviewRegistration or InstanceOperation.ManageRegistrationQuestions or
            InstanceOperation.ManageInvitations or InstanceOperation.ManageReservedIds or
            InstanceOperation.ManageEmailDomains or InstanceOperation.PreviewEmailTemplates or
            InstanceOperation.SendNotifications or InstanceOperation.PublishAnnouncements or
            InstanceOperation.ManageMaintenance or InstanceOperation.SearchAdministrativeAudit => true,
            InstanceOperation.ConfigureRegistration or InstanceOperation.ConfigureInvitationPolicy or
            InstanceOperation.ConfigureIdentityPolicy or InstanceOperation.EditEmailTemplates or
            InstanceOperation.SendTestEmail or InstanceOperation.ConfigureVerificationCodes or
            InstanceOperation.ConfigureSecurity or InstanceOperation.ConfigureSessions or
            InstanceOperation.ConfigureDeletion or InstanceOperation.ConfigureRetention => Role == AccountRole.Root,
            InstanceOperation.ClearAuditLogs => false,
            _ => false
        };
    }

    public bool AllowsIntervention(
        AccountLifecycle lifecycle,
        DateTimeOffset now,
        AccountRole target,
        AccountIntervention intervention)
    {
        if (!CanAdminister(lifecycle, now) || !Outranks(target))
        {
            return false;
        }

        return intervention switch
        {
            AccountIntervention.InspectAccount or AccountIntervention.ChangeUserId or
            AccountIntervention.RevokeSessions or AccountIntervention.ModerateAccount or
            AccountIntervention.ManageMemorialStatus or AccountIntervention.DeleteAccount or
            AccountIntervention.ResetPassword or AccountIntervention.RequirePasswordChange or
            AccountIntervention.ClearPasskeys or AccountIntervention.ClearTotp => true,
            AccountIntervention.ReplaceEmail or AccountIntervention.DisableAdvancedProtection =>
                Role == AccountRole.Root,
            _ => false
        };
    }

    public bool CanChangeRole(
        AccountLifecycle lifecycle,
        DateTimeOffset now,
        AccountAuthority target,
        AccountRole requested)
    {
        ArgumentNullException.ThrowIfNull(target);
        return CanAdminister(lifecycle, now)
            && Role == AccountRole.Root
            && (target.Role, requested) is (AccountRole.User, AccountRole.Admin)
                or (AccountRole.Admin, AccountRole.User)
            && target.AllowsTransition(requested);
    }

    public bool CanResign(AccountLifecycle lifecycle, DateTimeOffset now) =>
        CanAdminister(lifecycle, now) && Role == AccountRole.Admin;

    public bool CanChangeRoleFromConsole(AccountRole requested) => AllowsTransition(requested);

    private bool AllowsTransition(AccountRole requested) =>
        (Role, requested) switch
        {
            (AccountRole.User or AccountRole.Admin, AccountRole.Root) => TwoFactorEnabled,
            (AccountRole.User, AccountRole.Admin) => TwoFactorEnabled,
            (AccountRole.Root, AccountRole.Admin) => true,
            (AccountRole.Admin or AccountRole.Root, AccountRole.User) => true,
            _ => false
        };

    private bool Outranks(AccountRole target) =>
        (Role, target) switch
        {
            (AccountRole.Root, AccountRole.Admin or AccountRole.User) => true,
            (AccountRole.Admin, AccountRole.User) => true,
            _ => false
        };
}
