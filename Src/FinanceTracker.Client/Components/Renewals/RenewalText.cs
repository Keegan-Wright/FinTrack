using System.Globalization;
using FinanceTracker.Contracts.Renewals;
using MudBlazor;

namespace FinanceTracker.Client.Components.Renewals;

/// <summary>
/// How renewals read on the renewals page, a renewal's own page and wherever else they show.
/// </summary>
public static class RenewalText
{
    /// <summary>
    /// The kinds in the order the picker lists them.
    /// </summary>
    public static IReadOnlyList<RenewalKind> Kinds { get; } =
    [
        RenewalKind.Insurance, RenewalKind.Mot, RenewalKind.Service, RenewalKind.Mortgage, RenewalKind.TvLicence,
        RenewalKind.Passport, RenewalKind.DrivingLicence, RenewalKind.Warranty, RenewalKind.Other
    ];

    /// <summary>
    /// The kind as the user reads it, e.g. <c>TV licence</c>.
    /// </summary>
    /// <param name="kind">The kind.</param>
    public static string KindName(RenewalKind kind) => kind switch
    {
        RenewalKind.Insurance => "Insurance",
        RenewalKind.Mot => "MOT",
        RenewalKind.Service => "Service",
        RenewalKind.Mortgage => "Mortgage deal",
        RenewalKind.TvLicence => "TV licence",
        RenewalKind.Passport => "Passport",
        RenewalKind.DrivingLicence => "Driving licence",
        RenewalKind.Warranty => "Warranty",
        _ => "Other"
    };

    /// <summary>
    /// The icon the kind is shown with.
    /// </summary>
    /// <param name="kind">The kind.</param>
    public static string KindIcon(RenewalKind kind) => kind switch
    {
        RenewalKind.Insurance => Icons.Material.Outlined.Shield,
        RenewalKind.Mot => Icons.Material.Outlined.CarRepair,
        RenewalKind.Service => Icons.Material.Outlined.Build,
        RenewalKind.Mortgage => Icons.Material.Outlined.House,
        RenewalKind.TvLicence => Icons.Material.Outlined.Tv,
        RenewalKind.Passport => Icons.Material.Outlined.Flight,
        RenewalKind.DrivingLicence => Icons.Material.Outlined.Badge,
        RenewalKind.Warranty => Icons.Material.Outlined.VerifiedUser,
        _ => Icons.Material.Outlined.EventRepeat
    };

    /// <summary>
    /// What it is and who it's with, e.g. <c>Insurance · Example Insurer</c>.
    /// </summary>
    /// <param name="renewal">The renewal.</param>
    public static string Summary(Renewal renewal)
    {
        ArgumentNullException.ThrowIfNull(renewal);

        string kind = KindName(renewal.Kind);

        if (renewal.Provider is not { } provider)
        {
            return kind;
        }

        return $"{kind} · {provider}";
    }

    /// <summary>
    /// When it's due, e.g. <c>Due 14 Mar 2027 · in 30 days</c>, or <c>Was due 2 Mar 2027</c> once it's passed.
    /// </summary>
    /// <param name="renewal">The renewal.</param>
    /// <param name="today">Today where the user is.</param>
    public static string Due(Renewal renewal, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(renewal);

        if (renewal.RenewsOn < today)
        {
            return $"Was due {Day(renewal.RenewsOn)}";
        }

        return $"Due {Day(renewal.RenewsOn)} · {DueIn(renewal.RenewsOn, today)}";
    }

    /// <summary>
    /// When it's due to follow its name, e.g. <c>due 14 Mar 2027</c> or <c>was due 2 Mar 2027</c>.
    /// </summary>
    /// <param name="renewal">The renewal.</param>
    /// <param name="today">Today where the user is.</param>
    public static string DueClause(Renewal renewal, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(renewal);

        if (renewal.RenewsOn < today)
        {
            return $"was due {Day(renewal.RenewsOn)}";
        }

        return $"due {Day(renewal.RenewsOn)}";
    }

    /// <summary>
    /// How soon a date is, e.g. <c>today</c>, <c>tomorrow</c>, <c>in 30 days</c> or <c>in 4 months</c>.
    /// </summary>
    /// <param name="due">The date.</param>
    /// <param name="today">Today where the user is.</param>
    public static string DueIn(DateOnly due, DateOnly today)
    {
        int days = due.DayNumber - today.DayNumber;

        if (days <= 0)
        {
            return "today";
        }

        if (days == 1)
        {
            return "tomorrow";
        }

        if (days < 60)
        {
            return $"in {days} days";
        }

        int months = ((due.Year - today.Year) * 12) + due.Month - today.Month;

        if (months < 24)
        {
            return $"in {months} months";
        }

        return $"in {months / 12} years";
    }

    /// <summary>
    /// How often it renews and when the user hears, e.g. <c>Every year · reminded 30 days before</c>.
    /// </summary>
    /// <param name="renewal">The renewal.</param>
    public static string Schedule(Renewal renewal)
    {
        ArgumentNullException.ThrowIfNull(renewal);

        string every = Every(renewal.RenewEveryMonths);

        if (renewal.RemindDaysBefore == 0)
        {
            return $"{every} · reminded on the day";
        }

        if (renewal.RemindDaysBefore == 1)
        {
            return $"{every} · reminded the day before";
        }

        return $"{every} · reminded {renewal.RemindDaysBefore} days before";
    }

    /// <summary>
    /// How often, e.g. <c>Every year</c>, <c>Every 10 years</c> or <c>Every 6 months</c>.
    /// </summary>
    /// <param name="months">How many months it runs.</param>
    public static string Every(int months)
    {
        if (months == 12)
        {
            return "Every year";
        }

        if (months % 12 == 0)
        {
            return $"Every {months / 12} years";
        }

        if (months == 1)
        {
            return "Every month";
        }

        return $"Every {months} months";
    }

    /// <summary>
    /// Whose it is when it's shared, e.g. <c>Sam's · you can see it</c>, null for the user's own.
    /// </summary>
    /// <param name="renewal">The renewal.</param>
    public static string? Shared(Renewal renewal)
    {
        ArgumentNullException.ThrowIfNull(renewal);

        if (renewal.SharedBy is not { } sharedBy)
        {
            return null;
        }

        if (renewal.CanChange)
        {
            return $"{sharedBy}'s · you can change it";
        }

        return $"{sharedBy}'s · you can see it";
    }

    /// <summary>
    /// How many documents are kept with it, e.g. <c>2 documents</c>, null for none.
    /// </summary>
    /// <param name="renewal">The renewal.</param>
    public static string? Documents(Renewal renewal)
    {
        ArgumentNullException.ThrowIfNull(renewal);

        if (renewal.DocumentCount == 0)
        {
            return null;
        }

        if (renewal.DocumentCount == 1)
        {
            return "1 document";
        }

        return $"{renewal.DocumentCount} documents";
    }

    /// <summary>
    /// A day, e.g. <c>14 Mar 2027</c>.
    /// </summary>
    /// <param name="day">The day.</param>
    public static string Day(DateOnly day) => day.ToString("d MMM yyyy", CultureInfo.CurrentCulture);
}
