using FinanceTracker.Infrastructure.Sharing;
using ContractPastRenewal = FinanceTracker.Contracts.Renewals.PastRenewal;
using ContractRenewal = FinanceTracker.Contracts.Renewals.Renewal;
using ContractRenewalKind = FinanceTracker.Contracts.Renewals.RenewalKind;
using DomainRenewal = FinanceTracker.Domain.Renewals.Renewal;
using DomainRenewalKind = FinanceTracker.Domain.Renewals.RenewalKind;

namespace FinanceTracker.Infrastructure.Renewals;

/// <summary>
/// Maps renewals between the domain and the API.
/// </summary>
internal static class RenewalMapper
{
    /// <summary>
    /// A renewal as the API returns it.
    /// </summary>
    /// <param name="visible">The renewal, with who shared it and whether the user can change it.</param>
    /// <param name="today">Today where the user is.</param>
    /// <param name="names">The names of the bills and assets the user sees, by id.</param>
    /// <param name="documentCount">How many documents are kept with it.</param>
    /// <param name="isInView">Whether it shows in the user's chosen view.</param>
    public static ContractRenewal ToContract(VisibleItem<DomainRenewal> visible, DateOnly today,
        IReadOnlyDictionary<Guid, string> names, int documentCount, bool isInView)
    {
        DomainRenewal renewal = visible.Item;

        return new ContractRenewal
        {
            Id = renewal.Id,
            Name = renewal.Name,
            Kind = ToContract(renewal.Kind),
            Provider = renewal.Provider,
            Reference = renewal.Reference,
            Notes = renewal.Notes,
            RenewsOn = renewal.RenewsOn,
            RenewEveryMonths = renewal.RenewEveryMonths,
            RemindDaysBefore = renewal.RemindDaysBefore,
            IsDueSoon = renewal.IsReminderDue(today),
            IsOverdue = renewal.RenewsOn < today,
            BillId = renewal.BillId,
            BillName = NameOf(names, renewal.BillId),
            AssetId = renewal.AssetId,
            AssetName = NameOf(names, renewal.AssetId),
            DocumentCount = documentCount,
            History = renewal.History.Reverse()
                .Select(static x => new ContractPastRenewal { Due = x.Due, RenewedOn = x.RenewedOn })
                .ToList(),
            BelongsToHouseholdMemberId = renewal.BelongsToHouseholdMemberId,
            SharedBy = visible.SharedBy,
            CanChange = visible.CanChange,
            IsInView = isInView
        };
    }

    /// <summary>
    /// A kind as the API sends it.
    /// </summary>
    /// <param name="kind">The kind.</param>
    public static ContractRenewalKind ToContract(DomainRenewalKind kind) => (ContractRenewalKind)kind;

    /// <summary>
    /// A kind as the domain has it.
    /// </summary>
    /// <param name="kind">The kind.</param>
    public static DomainRenewalKind ToDomain(ContractRenewalKind kind) => (DomainRenewalKind)kind;

    /// <summary>
    /// The name for <paramref name="id"/>, null without one or when the user doesn't see it.
    /// </summary>
    /// <param name="names">The names, by id.</param>
    /// <param name="id">The id.</param>
    private static string? NameOf(IReadOnlyDictionary<Guid, string> names, Guid? id)
    {
        if (id is not { } found)
        {
            return null;
        }

        return names.GetValueOrDefault(found);
    }
}
