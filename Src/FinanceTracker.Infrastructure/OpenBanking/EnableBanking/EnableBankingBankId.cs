namespace FinanceTracker.Infrastructure.OpenBanking.EnableBanking;

/// <summary>
/// How Enable Banking knows a bank, by its country and name together. Kept as one provider id, e.g.
/// <c>FI:Example Bank</c>, as the country code never holds the separator.
/// </summary>
/// <param name="Country">The bank's country, an ISO 3166-1 alpha-2 code.</param>
/// <param name="Name">The bank's name.</param>
public sealed record EnableBankingBankId(string Country, string Name)
{
    /// <summary>
    /// Between the country and the name.
    /// </summary>
    private const char Separator = ':';

    /// <summary>
    /// The bank a provider id names.
    /// </summary>
    /// <param name="providerId">The provider id, as <see cref="ToString"/> gives it.</param>
    /// <exception cref="ArgumentException">It doesn't name an Enable Banking bank.</exception>
    public static EnableBankingBankId Parse(string providerId)
    {
        ArgumentNullException.ThrowIfNull(providerId);

        int separatorAt = providerId.IndexOf(Separator, StringComparison.Ordinal);

        if (separatorAt <= 0 || separatorAt == providerId.Length - 1)
        {
            throw new ArgumentException($"'{providerId}' doesn't name an Enable Banking bank.", nameof(providerId));
        }

        return new EnableBankingBankId(providerId[..separatorAt], providerId[(separatorAt + 1)..]);
    }

    /// <summary>
    /// The provider id, the country then the name.
    /// </summary>
    public override string ToString() => $"{Country}{Separator}{Name}";
}
