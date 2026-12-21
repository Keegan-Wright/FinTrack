namespace FinanceTracker.Contracts.Renewals;

/// <summary>
/// What a renewal is.
/// </summary>
public enum RenewalKind
{
    /// <summary>
    /// Insurance, e.g. for a car, a home or travel.
    /// </summary>
    Insurance = 0,

    /// <summary>
    /// A vehicle's MOT.
    /// </summary>
    Mot = 1,

    /// <summary>
    /// A TV licence.
    /// </summary>
    TvLicence = 2,

    /// <summary>
    /// A passport.
    /// </summary>
    Passport = 3,

    /// <summary>
    /// A driving licence's photocard.
    /// </summary>
    DrivingLicence = 4,

    /// <summary>
    /// A warranty or service plan.
    /// </summary>
    Warranty = 5,

    /// <summary>
    /// Anything else with a date to renew by.
    /// </summary>
    Other = 6
}
