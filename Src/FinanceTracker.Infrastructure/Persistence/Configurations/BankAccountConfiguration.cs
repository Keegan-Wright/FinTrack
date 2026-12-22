using FinanceTracker.Domain.OpenBanking.Accounts;
using FinanceTracker.Domain.OpenBanking.Connections;
using FinanceTracker.Infrastructure.Common.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinanceTracker.Infrastructure.Persistence.Configurations;

/// <summary>
/// Maps <see cref="BankAccount"/> to its table.
/// </summary>
internal sealed class BankAccountConfiguration : AggregateRootConfiguration<BankAccount>
{
    /// <inheritdoc/>
    protected override void ConfigureAggregate(EntityTypeBuilder<BankAccount> builder)
    {
        builder.ToTable("BankAccounts");

        builder.Property(x => x.AccountType).Encrypted();
        builder.Property(x => x.DisplayName).Encrypted();
        builder.Property(x => x.Currency).Encrypted();
        builder.Property(x => x.SavingsChosen).Encrypted();
        builder.Ignore(x => x.IsSavings);
        builder.Property(x => x.IsaChosen).Encrypted();
        builder.Ignore(x => x.IsIsa);

        // Whether it's an account or a card, which says no more than the account type next to it
        builder.Property(x => x.Kind).Encrypted();
        builder.Property(x => x.HistoryBackfilled).Encrypted();

        builder.HasOne<BankConnection>()
            .WithMany()
            .HasForeignKey(x => x.ConnectionId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Property(x => x.TransactionsSyncedThrough).HasConversion<string>();

        builder.HasMany(x => x.Links)
            .WithOne()
            .HasForeignKey("AccountId")
            .OnDelete(DeleteBehavior.Cascade);

        builder.Navigation(x => x.Links).HasField("_links").AutoInclude();

        builder.ComplexProperty(x => x.Balance, balance =>
        {
            balance.Property(x => x.Available).HasColumnName("Balance_Available").Encrypted();
            balance.Property(x => x.Current).HasColumnName("Balance_Current").Encrypted();
            balance.Property(x => x.AsOf).HasColumnName("Balance_AsOf").Encrypted();
            balance.Property(x => x.CreditLimit).HasColumnName("Balance_CreditLimit").Encrypted();
        });

        builder.ComplexProperty(x => x.Card, card =>
        {
            card.Property(x => x.Network).HasColumnName("Card_Network").Encrypted();
            card.Property(x => x.CardType).HasColumnName("Card_CardType").Encrypted();
            card.Property(x => x.PartialNumber).HasColumnName("Card_PartialNumber").Encrypted();
            card.Property(x => x.NameOnCard).HasColumnName("Card_NameOnCard").Encrypted();
            card.Property(x => x.ValidTo).HasColumnName("Card_ValidTo").Encrypted();
        });

        builder.ComplexProperty(x => x.Identifier, identifier =>
        {
            identifier.Property(x => x.SortCode).HasColumnName("Identifier_SortCode").Encrypted();
            identifier.Property(x => x.Number).HasColumnName("Identifier_Number").Encrypted();
            identifier.Property(x => x.Iban).HasColumnName("Identifier_Iban").Encrypted();
        });

        builder.HasMany(x => x.StandingOrders)
            .WithOne()
            .HasForeignKey("AccountId")
            .OnDelete(DeleteBehavior.Cascade);

        builder.Navigation(x => x.StandingOrders).HasField("_standingOrders");

        builder.HasMany(x => x.DirectDebits)
            .WithOne()
            .HasForeignKey("AccountId")
            .OnDelete(DeleteBehavior.Cascade);

        builder.Navigation(x => x.DirectDebits).HasField("_directDebits");
    }
}
