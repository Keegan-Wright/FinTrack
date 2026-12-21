using FinanceTracker.Domain.Assets;
using FinanceTracker.Domain.Bills;
using FinanceTracker.Domain.Renewals;

namespace FinanceTracker.Infrastructure.EmergencyPacks;

/// <summary>
/// The words the pack uses for kinds of things and how often a bill comes.
/// </summary>
internal static class PackText
{
    /// <summary>
    /// What a kind of asset is called, e.g. Pension.
    /// </summary>
    /// <param name="kind">The kind.</param>
    public static string AssetKind(AssetKind kind) => kind switch
    {
        Domain.Assets.AssetKind.Property => "Property",
        Domain.Assets.AssetKind.Pension => "Pension",
        Domain.Assets.AssetKind.Investments => "Investments",
        Domain.Assets.AssetKind.Vehicle => "Vehicle",
        Domain.Assets.AssetKind.Cash => "Cash",
        _ => "Other"
    };

    /// <summary>
    /// What a kind of renewal is called, e.g. MOT.
    /// </summary>
    /// <param name="kind">The kind.</param>
    public static string RenewalKind(RenewalKind kind) => kind switch
    {
        Domain.Renewals.RenewalKind.Insurance => "Insurance",
        Domain.Renewals.RenewalKind.Mot => "MOT",
        Domain.Renewals.RenewalKind.Service => "Service",
        Domain.Renewals.RenewalKind.Mortgage => "Mortgage deal",
        Domain.Renewals.RenewalKind.TvLicence => "TV licence",
        Domain.Renewals.RenewalKind.Passport => "Passport",
        Domain.Renewals.RenewalKind.DrivingLicence => "Driving licence",
        Domain.Renewals.RenewalKind.Warranty => "Warranty",
        _ => "Other"
    };

    /// <summary>
    /// How often a bill comes, e.g. monthly.
    /// </summary>
    /// <param name="frequency">How often.</param>
    public static string Frequency(BillFrequency frequency) => frequency switch
    {
        BillFrequency.Weekly => "weekly",
        BillFrequency.Fortnightly => "fortnightly",
        BillFrequency.FourWeekly => "every 4 weeks",
        BillFrequency.Monthly => "monthly",
        BillFrequency.Quarterly => "quarterly",
        _ => "yearly"
    };

    /// <summary>
    /// The details joined with a dot between them, null when there are none.
    /// </summary>
    /// <param name="parts">The details, any of them null or blank.</param>
    public static string? Joined(params string?[] parts)
    {
        List<string> kept = parts.Where(static x => !string.IsNullOrWhiteSpace(x)).Select(static x => x!).ToList();

        if (kept.Count == 0)
        {
            return null;
        }

        return string.Join(" · ", kept);
    }
}
