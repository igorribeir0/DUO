namespace Duo.Domain.Enums;

public enum LoanStatus
{
    PendingConfirmation = 1,
    Open = 2,
    PartiallySettled = 3,
    Settled = 4,
    Rejected = 5,
    Cancelled = 6
}
