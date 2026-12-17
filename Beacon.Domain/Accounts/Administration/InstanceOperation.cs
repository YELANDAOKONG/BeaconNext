namespace Beacon.Domain.Accounts.Administration;

public enum InstanceOperation
{
    ViewServiceStatus,
    CreateAccount,
    ReviewRegistration,
    ManageRegistrationQuestions,
    ManageInvitations,
    ManageReservedIds,
    ManageEmailDomains,
    PreviewEmailTemplates,
    SendNotifications,
    PublishAnnouncements,
    ManageMaintenance,
    SearchAdministrativeAudit,
    ConfigureRegistration,
    ConfigureInvitationPolicy,
    ConfigureIdentityPolicy,
    EditEmailTemplates,
    SendTestEmail,
    ConfigureVerificationCodes,
    ConfigureSecurity,
    ConfigureSessions,
    ConfigureDeletion,
    ConfigureRetention,
    ClearAuditLogs
}
