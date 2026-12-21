using FinanceTracker.Contracts.OpenBanking;
using FinanceTracker.Domain.OpenBanking.Accounts;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Infrastructure.OpenBanking.TrueLayer.Contracts;

namespace FinanceTracker.Infrastructure.OpenBanking.TrueLayer;

/// <summary>
/// Translates TrueLayer payloads into domain details and contracts. Timestamps are normalised to UTC.
/// </summary>
internal static class TrueLayerMappings
{
    // TrueLayer's own category for transfers, whichever bank the transaction came from
    /// <summary>
    /// TrueLayer's category for a transfer.
    /// </summary>
    private const string TransferCategory = "TRANSFER";

    extension(ExternalOpenBankingAccountStandingOrder standingOrder)
    {
        public StandingOrderDetails ToDetails() => new(
            standingOrder.Reference,
            standingOrder.Payee,
            standingOrder.Frequency,
            standingOrder.Status,
            standingOrder.Currency,
            standingOrder.NextPaymentDate.ToUtc(),
            standingOrder.NextPaymentAmount,
            standingOrder.FirstPaymentDate.ToUtc(),
            standingOrder.FirstPaymentAmount,
            standingOrder.FinalPaymentDate.ToUtc(),
            standingOrder.FinalPaymentAmount,
            standingOrder.Timestamp.ToUtc());
    }

    extension(ExternalOpenBankingDirectDebit directDebit)
    {
        public DirectDebitDetails ToDetails() => new(
            directDebit.DirectDebitId,
            directDebit.Name,
            directDebit.Status,
            directDebit.PreviousPaymentTimestamp.ToUtc(),
            directDebit.PreviousPaymentAmount,
            directDebit.Currency,
            directDebit.Timestamp.ToUtc());
    }

    extension(ExternalOpenBankingAccountTransaction transaction)
    {
        public async Task<TransactionDetails> ToDetailsAsync(bool isPending, CancellationToken cancellationToken)
        {
            List<string> classifications = transaction.TransactionClassification is null
                ? []
                : await transaction.TransactionClassification.ToListAsync(cancellationToken);

            return new TransactionDetails(
                transaction.TransactionId,
                transaction.Description,
                ParseTransactionType(transaction),
                transaction.TransactionCategory,
                transaction.Amount,
                transaction.Currency,
                transaction.Timestamp.ToUtc(),
                isPending,
                classifications,
                new TransactionMetadata(
                    NullIfBlank(transaction.Meta?.ProviderReference),
                    NullIfBlank(transaction.Meta?.ProviderCategory),
                    NullIfBlank(transaction.MerchantName),
                    NullIfBlank(transaction.Meta?.CounterPartyPreferredName),
                    NullIfBlank(transaction.Meta?.DebtorAccountName)),
                string.Equals(transaction.TransactionCategory, TransferCategory, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>
        /// A card transaction as ours. TrueLayer doesn't say how card amounts are signed, so the sign comes from the
        /// type a debit (spending) is money out, a credit (a repayment or refund) money in, as on an account.
        /// </summary>
        /// <param name="isPending">Whether it's pending.</param>
        /// <param name="cancellationToken">Stops the work.</param>
        public async Task<TransactionDetails> ToCardDetailsAsync(bool isPending, CancellationToken cancellationToken)
        {
            TransactionDetails details = await transaction.ToDetailsAsync(isPending, cancellationToken);

            decimal amount = Math.Abs(details.Amount);

            if (details.Type == TransactionType.Debit)
            {
                amount = -amount;
            }

            return details with { Amount = amount };
        }
    }

    extension(ExternalOpenBankingAccessResponse tokens)
    {
        public AggregatorTokens ToTokens() => new(tokens.AccessToken, tokens.RefreshToken, tokens.ExpiresIn);
    }

    extension(ExternalOpenBankingAccountConnection connection)
    {
        public async Task<AggregatorConnection> ToConnectionAsync(CancellationToken cancellationToken)
        {
            ExternalOpenBankingAccountConnectionProvider provider =
                connection.Provider ?? throw new InvalidOperationException();

            List<string> scopes = connection.Scopes is null
                ? []
                : await connection.Scopes.ToListAsync(cancellationToken);

            return new AggregatorConnection(provider.ProviderId, provider.DisplayName, provider.LogoUri, scopes,
                connection.ConsentExpiresAt.ToUtc());
        }
    }

    extension(ExternalOpenBankingAccount account)
    {
        public AggregatorAccount ToAccount() => new(account.AccountId, account.AccountType, account.DisplayName,
            account.Currency,
            AccountIdentifier.Create(account.AccountNumber?.SortCode, account.AccountNumber?.Number,
                account.AccountNumber?.Iban));
    }

    extension(ExternalOpenBankingCard card)
    {
        public AggregatorCard ToCard() =>
            new(card.AccountId, card.AccountType(), card.DisplayName, card.Currency, card.ToDetails());

        public CardDetails ToDetails() => new(
            NullIfBlank(card.CardNetwork),
            NullIfBlank(card.CardType),
            NullIfBlank(card.PartialCardNumber),
            NullIfBlank(card.NameOnCard),
            card.ValidTo?.ToUtc());

        /// <summary>
        /// How the card is shown alongside accounts, e.g. <c>CREDIT_CARD</c>, as cards have no account type.
        /// </summary>
        public string AccountType()
        {
            if (string.IsNullOrWhiteSpace(card.CardType))
            {
                return "CARD";
            }

            return $"{card.CardType.ToUpperInvariant()}_CARD";
        }
    }

    extension(ExternalOpenBankingAccountBalance balance)
    {
        public AccountBalance ToAccountBalance() =>
            new(balance.Available, balance.Current, balance.UpdateTimestamp.ToUtc());

        /// <summary>
        /// The card's balance in our terms. TrueLayer reports what's owed on a card as its current balance, assumed
        /// to be positive when owed (their docs don't say), so it's negated. Owed is money the user doesn't have, and
        /// a card paid off past zero comes out positive. Available is the credit left to spend.
        /// </summary>
        public AccountBalance ToCardBalance() =>
            new(balance.Available, -balance.Current, balance.UpdateTimestamp.ToUtc(), balance.CreditLimit);
    }

    // Banks leave out the fields they don't fill, which deserialise as empty
    /// <summary>
    /// The value, or null when it's blank.
    /// </summary>
    /// <param name="value">The value.</param>
    private static string? NullIfBlank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;

    extension(ExternalOpenBankingProvider provider)
    {
        /// <summary>
        /// The bank as pages see it, so TrueLayer's payload stays on the server.
        /// </summary>
        /// <param name="cancellationToken">Stops the work.</param>
        public async Task<OpenBankingProvider> ToContractAsync(CancellationToken cancellationToken) => new()
        {
            ProviderId = provider.ProviderId,
            DisplayName = provider.DisplayName,
            Country = provider.Country,
            LogoUrl = provider.LogoUrl,
            Scopes = provider.Scopes is null ? [] : await provider.Scopes.ToListAsync(cancellationToken)
        };
    }

    /// <summary>
    /// TrueLayer reports <c>DEBIT</c> / <c>CREDIT</c>
    /// </summary>
    /// <param name="transaction">The transaction as TrueLayer sends it.</param>
    private static TransactionType ParseTransactionType(ExternalOpenBankingAccountTransaction transaction) =>
        Enum.TryParse(transaction.TransactionType, true, out TransactionType type)
            ? type
            : decimal.IsNegative(transaction.Amount)
                ? TransactionType.Debit
                : TransactionType.Credit;

    extension(DateTime value)
    {
        /// <summary>
        /// The time in UTC. One without a kind is taken as UTC already.
        /// </summary>
        internal DateTime ToUtc() => value.Kind switch
        {
            DateTimeKind.Utc => value,
            DateTimeKind.Local => value.ToUniversalTime(),
            _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
        };
    }
}
