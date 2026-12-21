using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using FinanceTracker.Contracts.OpenBanking;
using FinanceTracker.Domain.OpenBanking.Accounts;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Infrastructure.OpenBanking.EnableBanking.Contracts;

namespace FinanceTracker.Infrastructure.OpenBanking.EnableBanking;

/// <summary>
/// Maps Enable Banking's shapes into FinTrack's.
/// </summary>
internal static class EnableBankingMappings
{
    /// <summary>
    /// The indicator for money going out.
    /// </summary>
    private const string MoneyOut = "DBIT";

    /// <summary>
    /// The account type of a card.
    /// </summary>
    private const string CardAccountType = "CARD";

    /// <summary>
    /// What a transaction is called when the bank says nothing about it.
    /// </summary>
    private const string UnnamedTransaction = "Transaction";

    /// <summary>
    /// What an account is called when the bank gives it no name.
    /// </summary>
    private const string UnnamedAccount = "Account";

    /// <summary>
    /// The balances that are the account's balance, best first. Booked ones first, as they match the statement.
    /// </summary>
    /// <remarks>
    /// The codes are ISO 20022's, as listed in Enable Banking's
    /// <see href="https://enablebanking.com/docs/api/reference/#balancestatus">BalanceStatus</see>.
    /// </remarks>
    private static readonly string[] CurrentBalanceTypes = ["CLBD", "ITBD", "XPCD", "OPBD", "CLAV", "ITAV", "OPAV"];

    /// <summary>
    /// The balances that are what can be spent, best first.
    /// </summary>
    /// <remarks>
    /// The codes are ISO 20022's, as listed in Enable Banking's
    /// <see href="https://enablebanking.com/docs/api/reference/#balancestatus">BalanceStatus</see>.
    /// </remarks>
    private static readonly string[] AvailableBalanceTypes = ["ITAV", "CLAV", "XPCD", "OPAV", "FWAV"];

    extension(EnableBankingBank bank)
    {
        /// <summary>
        /// The bank as one that can be connected.
        /// </summary>
        /// <param name="scopes">What a consent with it covers.</param>
        public OpenBankingProvider ToProvider(IReadOnlyList<string> scopes) => new()
        {
            ProviderId = new EnableBankingBankId(bank.Country, bank.Name).ToString(),
            DisplayName = bank.Name,
            Country = bank.Country.ToLowerInvariant(),
            LogoUrl = bank.Logo ?? string.Empty,
            Scopes = scopes
        };
    }

    extension(EnableBankingAccount account)
    {
        /// <summary>
        /// Whether it's a card's account.
        /// </summary>
        public bool IsCard =>
            string.Equals(account.CashAccountType, CardAccountType, StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// The account in our terms. Its id is the one that lasts across sessions, so it stays the same account once
        /// the consent is renewed. It's called by its description, then its product, and only then by its holder's
        /// name, which is what Enable Banking's <c>name</c> holds.
        /// </summary>
        public AggregatorAccount ToAccount() => new(
            account.IdentificationHash,
            AccountType(account.CashAccountType),
            FirstNamed(account.Details, account.Product, account.Name) ?? UnnamedAccount,
            account.Currency,
            AccountIdentifier.Create(null, null, account.AccountId?.Iban));
    }

    extension(List<EnableBankingBalance> balances)
    {
        /// <summary>
        /// The account's balance and what can be spent, from the best of the bank's balances. Null when it gave
        /// none.
        /// </summary>
        /// <param name="now">The time now, in UTC, for when a balance doesn't say when it's from.</param>
        public AccountBalance? ToAccountBalance(DateTime now)
        {
            EnableBankingBalance? current = Preferred(balances, CurrentBalanceTypes) ?? balances.FirstOrDefault();

            if (current is null)
            {
                return null;
            }

            EnableBankingBalance available = Preferred(balances, AvailableBalanceTypes) ?? current;

            return new AccountBalance(available.BalanceAmount.Amount, current.BalanceAmount.Amount,
                AsOf(current, now));
        }
    }

    extension(IEnumerable<EnableBankingTransaction> transactions)
    {
        /// <summary>
        /// The transactions in our terms. Each gets the bank's reference as its id, or one made from what it is
        /// when there's none, numbered when two are alike so neither is lost.
        /// </summary>
        /// <param name="isPending">Whether they're pending.</param>
        /// <param name="today">The day now, for a transaction without one.</param>
        public List<TransactionDetails> ToDetails(bool isPending, DateOnly today)
        {
            Dictionary<string, int> seen = new(StringComparer.Ordinal);
            List<TransactionDetails> details = [];

            foreach (EnableBankingTransaction transaction in transactions)
            {
                string id = BaseId(transaction);
                int count = seen.GetValueOrDefault(id) + 1;
                seen[id] = count;

                if (count > 1)
                {
                    id = $"{id}#{count}";
                }

                details.Add(ToDetails(transaction, id, isPending, today));
            }

            return details;
        }
    }

    /// <summary>
    /// One transaction in our terms. The amount is signed by its indicator, as banks differ in how they sign it.
    /// </summary>
    /// <param name="transaction">The transaction.</param>
    /// <param name="id">Its id.</param>
    /// <param name="isPending">Whether it's pending.</param>
    /// <param name="today">The day now, for a transaction without one.</param>
    private static TransactionDetails ToDetails(EnableBankingTransaction transaction, string id, bool isPending,
        DateOnly today)
    {
        bool isMoneyOut = IsMoneyOut(transaction);
        decimal amount = Math.Abs(transaction.TransactionAmount.Amount);

        if (isMoneyOut)
        {
            amount = -amount;
        }

        string? counterparty = Counterparty(transaction);

        string? description = FirstNamed(Remittance(transaction), counterparty,
            transaction.BankTransactionCode?.Description);

        return new TransactionDetails(
            id,
            description ?? UnnamedTransaction,
            isMoneyOut ? TransactionType.Debit : TransactionType.Credit,
            BankTransaction.UnknownCategory,
            amount,
            transaction.TransactionAmount.Currency,
            Day(transaction, isPending, today).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc),
            isPending,
            [],
            new TransactionMetadata(
                NullIfBlank(transaction.ReferenceNumber),
                NullIfBlank(transaction.BankTransactionCode?.Code),
                null,
                counterparty,
                NullIfBlank(transaction.Debtor?.Name)),
            false);
    }

    /// <summary>
    /// The transaction's id before any numbering, the bank's reference or one made from what it is.
    /// </summary>
    /// <param name="transaction">The transaction.</param>
    private static string BaseId(EnableBankingTransaction transaction)
    {
        if (!string.IsNullOrWhiteSpace(transaction.EntryReference))
        {
            return transaction.EntryReference;
        }

        // The bank's transaction id isn't kept between calls, so it's no use as an id
        string fields = string.Join('|',
            transaction.BookingDate?.ToString("O", CultureInfo.InvariantCulture),
            transaction.TransactionDate?.ToString("O", CultureInfo.InvariantCulture),
            transaction.CreditDebitIndicator,
            transaction.TransactionAmount.Amount.ToString(CultureInfo.InvariantCulture),
            transaction.TransactionAmount.Currency,
            Remittance(transaction),
            Counterparty(transaction),
            transaction.ReferenceNumber);

        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(fields));

        return $"eb-{Convert.ToHexStringLower(hash)}";
    }

    /// <summary>
    /// Whether money went out.
    /// </summary>
    /// <param name="transaction">The transaction.</param>
    private static bool IsMoneyOut(EnableBankingTransaction transaction) =>
        string.Equals(transaction.CreditDebitIndicator, MoneyOut, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Who was on the other side, the payee when money went out and the payer when it came in.
    /// </summary>
    /// <param name="transaction">The transaction.</param>
    private static string? Counterparty(EnableBankingTransaction transaction)
    {
        if (IsMoneyOut(transaction))
        {
            return NullIfBlank(transaction.Creditor?.Name);
        }

        return NullIfBlank(transaction.Debtor?.Name);
    }

    /// <summary>
    /// The payment's description as one line, null when there's none.
    /// </summary>
    /// <param name="transaction">The transaction.</param>
    private static string? Remittance(EnableBankingTransaction transaction)
    {
        if (transaction.RemittanceInformation is null)
        {
            return null;
        }

        return NullIfBlank(string.Join(' ',
            transaction.RemittanceInformation.Where(static x => !string.IsNullOrWhiteSpace(x))
                .Select(static x => x.Trim())));
    }

    /// <summary>
    /// The day it happened. A settled one goes by when it was booked, a pending one by when it was made.
    /// </summary>
    /// <param name="transaction">The transaction.</param>
    /// <param name="isPending">Whether it's pending.</param>
    /// <param name="today">The day now, for a transaction without one.</param>
    private static DateOnly Day(EnableBankingTransaction transaction, bool isPending, DateOnly today)
    {
        if (isPending)
        {
            return transaction.TransactionDate ?? transaction.BookingDate ?? transaction.ValueDate ?? today;
        }

        return transaction.BookingDate ?? transaction.TransactionDate ?? transaction.ValueDate ?? today;
    }

    /// <summary>
    /// Our account type for Enable Banking's, a current account being a transaction account as with TrueLayer.
    /// </summary>
    /// <param name="cashAccountType">Enable Banking's type.</param>
    private static string AccountType(string cashAccountType)
    {
        if (string.Equals(cashAccountType, "CACC", StringComparison.OrdinalIgnoreCase))
        {
            return "TRANSACTION";
        }

        if (string.Equals(cashAccountType, "SVGS", StringComparison.OrdinalIgnoreCase))
        {
            return "SAVINGS";
        }

        return cashAccountType.ToUpperInvariant();
    }

    /// <summary>
    /// The first balance of the types given, in their order, null when there's none of them.
    /// </summary>
    /// <param name="balances">The bank's balances.</param>
    /// <param name="types">The types, best first.</param>
    private static EnableBankingBalance? Preferred(List<EnableBankingBalance> balances, string[] types)
    {
        foreach (string type in types)
        {
            EnableBankingBalance? balance = balances.FirstOrDefault(x =>
                string.Equals(x.BalanceType, type, StringComparison.OrdinalIgnoreCase));

            if (balance is not null)
            {
                return balance;
            }
        }

        return null;
    }

    /// <summary>
    /// When a balance is from, its last change, else the start of its day, else now.
    /// </summary>
    /// <param name="balance">The balance.</param>
    /// <param name="now">The time now, in UTC.</param>
    private static DateTime AsOf(EnableBankingBalance balance, DateTime now)
    {
        if (balance.LastChangeDateTime is not null)
        {
            return balance.LastChangeDateTime.Value.UtcDateTime;
        }

        if (balance.ReferenceDate is not null)
        {
            return balance.ReferenceDate.Value.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        }

        return now;
    }

    /// <summary>
    /// The first of the values that isn't blank, null when all are.
    /// </summary>
    /// <param name="values">The values, best first.</param>
    private static string? FirstNamed(params string?[] values) =>
        values.Select(NullIfBlank).FirstOrDefault(static x => x is not null);

    /// <summary>
    /// The value trimmed, null when it's blank.
    /// </summary>
    /// <param name="value">The value.</param>
    private static string? NullIfBlank(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        return value.Trim();
    }
}
