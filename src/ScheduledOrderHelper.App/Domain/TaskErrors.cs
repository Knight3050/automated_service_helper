namespace ScheduledOrderHelper.App.Domain;

public enum TaskErrorCode
{
    None,
    LoginRequired,
    CaptchaRequired,
    SoldOut,
    ProductMismatch,
    SkuMismatch,
    AmountExceeded,
    AddressMismatch,
    RiskControl,
    AmbiguousPage,
    NetworkFailure
}
