namespace Beacon.Domain.Accounts.Administration;

public enum AccountIntervention
{
    InspectAccount,
    ChangeUserId,
    RevokeSessions,
    ModerateAccount,
    ManageMemorialStatus,
    DeleteAccount,
    ResetPassword,
    RequirePasswordChange,
    ClearPasskeys,
    ClearTotp,
    ReplaceEmail,
    DisableAdvancedProtection
}
