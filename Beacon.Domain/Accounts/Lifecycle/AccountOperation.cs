namespace Beacon.Domain.Accounts.Lifecycle;

public enum AccountOperation
{
    SignIn,
    ReadCommunity,
    WriteCommunity,
    ChangeUserId,
    ChangeEmail,
    ChangePassword,
    ManageCredentials,
    ResetPassword,
    RecoverAccount,
    ManageSessions,
    ViewPersonalAudit,
    AccessArchive,
    RequestDeletion,
    CancelDeletion,
    Administer
}
