namespace Beacon.Domain.Accounts.Lifecycle;

public enum AccountState
{
    Active,
    CoolingOff,
    Suspended,
    Banned,
    Memorialized,
    Deleted
}
