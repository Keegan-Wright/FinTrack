using FinanceTracker.Contracts.Renewals;

namespace FinanceTracker.Ai.Tools.Renewals;

/// <summary>
/// One thing the user renews by a date.
/// </summary>
/// <param name="Name">Its name, e.g. Car insurance.</param>
/// <param name="Kind">What it is, e.g. Insurance or Passport.</param>
/// <param name="Provider">Who it's with, null when not given.</param>
/// <param name="Due">The day it's due.</param>
/// <param name="DaysLeft">Days from today until it's due, less than 0 once it's passed.</param>
/// <param name="RenewEveryMonths">How many months it runs once renewed.</param>
/// <param name="Bill">The bill that pays it, null for none.</param>
/// <param name="Asset">The asset it's for, null for none.</param>
/// <param name="LastRenewed">When it was last renewed, null when never in FinTrack.</param>
/// <param name="Documents">How many documents are kept with it.</param>
/// <param name="SharedBy">Who shared it with the user, null for their own.</param>
public sealed record RenewalSummary(string Name, RenewalKind Kind, string? Provider, DateOnly Due, int DaysLeft,
    int RenewEveryMonths, string? Bill, string? Asset, DateOnly? LastRenewed, int Documents, string? SharedBy);
