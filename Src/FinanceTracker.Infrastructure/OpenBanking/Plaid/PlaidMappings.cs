using FinanceTracker.Domain.OpenBanking.Accounts;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Infrastructure.OpenBanking.Plaid.Contracts;

namespace FinanceTracker.Infrastructure.OpenBanking.Plaid;

/// <summary>
/// Maps Plaid's shapes into FinTrack's.
/// </summary>
internal static class PlaidMappings
{
    /// <summary>
    /// The type of a credit account, a card.
    /// </summary>
    private const string CreditType = "credit";

    /// <summary>
    /// How a card is shown alongside accounts.
    /// </summary>
    private const string CardAccountType = "CREDIT_CARD";

    /// <summary>
    /// Where a logo held in the address itself starts, Plaid's logos being base64 PNGs.
    /// </summary>
    internal const string LogoAddressPrefix = "data:image/png;base64,";

    /// <summary>
    /// Plaid's categories for money moving between the user's own accounts.
    /// </summary>
    private static readonly string[] TransferCategories = ["TRANSFER_IN", "TRANSFER_OUT"];

    extension(PlaidInstitution institution)
    {
        /// <summary>
        /// The bank's logo as an address holding it, empty when Plaid has none.
        /// </summary>
        public string LogoAddress()
        {
            if (string.IsNullOrWhiteSpace(institution.Logo))
            {
                return string.Empty;
            }

            return LogoAddressPrefix + institution.Logo;
        }
    }

    extension(PlaidAccount account)
    {
        /// <summary>
        /// Whether it's a credit card or another kind of credit.
        /// </summary>
        public bool IsCard => string.Equals(account.Type, CreditType, StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// Its currency, the ISO code or Plaid's own when it hasn't one.
        /// </summary>
        public string Currency =>
            account.Balances.IsoCurrencyCode ?? account.Balances.UnofficialCurrencyCode ?? string.Empty;

        /// <summary>
        /// The account in our terms. Plaid only gives the last digits of its number, so it has no identifier.
        /// </summary>
        public AggregatorAccount ToAccount() =>
            new(account.AccountId, AccountType(account), account.Name, account.Currency, null);

        /// <summary>
        /// The card in our terms.
        /// </summary>
        public AggregatorCard ToCard() => new(account.AccountId, CardAccountType, account.Name, account.Currency,
            new CardDetails(null, "CREDIT", account.Mask, null, null));

        /// <summary>
        /// Its balance, a card's owed amount made negative. Null when Plaid gives neither balance.
        /// </summary>
        /// <param name="now">The time now, for a balance Plaid doesn't date.</param>
        public AccountBalance? ToBalance(DateTime now)
        {
            PlaidBalances balances = account.Balances;

            if (balances.Current is null && balances.Available is null)
            {
                return null;
            }

            DateTime asOf = balances.LastUpdatedDatetime?.UtcDateTime ?? now;

            if (account.IsCard)
            {
                decimal owed = balances.Current ?? 0;
                decimal creditLeft = balances.Available ?? (balances.Limit ?? 0) - owed;

                return new AccountBalance(creditLeft, -owed, asOf, balances.Limit);
            }

            decimal current = balances.Current ?? balances.Available ?? 0;

            return new AccountBalance(balances.Available ?? current, current, asOf, null);
        }
    }

    extension(IEnumerable<PlaidTransaction> transactions)
    {
        /// <summary>
        /// The transactions in our terms.
        /// </summary>
        /// <param name="accountCurrency">The account's currency, for a transaction that doesn't say.</param>
        public List<TransactionDetails> ToDetails(string accountCurrency) =>
            [.. transactions.Select(x => ToDetails(x, accountCurrency))];
    }

    /// <summary>
    /// One transaction in our terms, its sign turned round so money going out is negative.
    /// </summary>
    /// <param name="transaction">The transaction.</param>
    /// <param name="accountCurrency">The account's currency, for a transaction that doesn't say.</param>
    private static TransactionDetails ToDetails(PlaidTransaction transaction, string accountCurrency)
    {
        decimal amount = -transaction.Amount;
        PlaidPersonalFinanceCategory? category = transaction.PersonalFinanceCategory;

        List<string> classifications = [];

        if (category is not null)
        {
            classifications.Add(category.Primary);

            if (!string.IsNullOrWhiteSpace(category.Detailed))
            {
                classifications.Add(category.Detailed);
            }
        }

        DateTime occurredAt = transaction.Datetime?.UtcDateTime
                              ?? transaction.Date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);

        return new TransactionDetails(
            transaction.TransactionId,
            NullIfBlank(transaction.MerchantName) ?? transaction.Name,
            amount < 0 ? TransactionType.Debit : TransactionType.Credit,
            BankTransaction.UnknownCategory,
            amount,
            transaction.IsoCurrencyCode ?? transaction.UnofficialCurrencyCode ?? accountCurrency,
            occurredAt,
            transaction.Pending,
            classifications,
            new TransactionMetadata(null, NullIfBlank(transaction.TransactionCode),
                NullIfBlank(transaction.MerchantName), null, null),
            category is not null && TransferCategories.Contains(category.Primary));
    }

    /// <summary>
    /// The account's type in our terms, e.g. <c>TRANSACTION</c> for a checking account.
    /// </summary>
    /// <param name="account">The account.</param>
    private static string AccountType(PlaidAccount account)
    {
        if (string.Equals(account.Subtype, "checking", StringComparison.OrdinalIgnoreCase))
        {
            return "TRANSACTION";
        }

        if (string.Equals(account.Subtype, "savings", StringComparison.OrdinalIgnoreCase))
        {
            return "SAVINGS";
        }

        string type = account.Subtype ?? account.Type;

        return type.Replace(' ', '_').ToUpperInvariant();
    }

    /// <summary>
    /// The text, null when there's none.
    /// </summary>
    /// <param name="text">The text.</param>
    private static string? NullIfBlank(string? text) => string.IsNullOrWhiteSpace(text) ? null : text;
}
