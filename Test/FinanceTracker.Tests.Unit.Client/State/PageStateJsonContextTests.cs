using System.Buffers;
using System.Reflection;
using FinanceTracker.Client.Components.Dashboard;
using FinanceTracker.Client.State;
using FinanceTracker.Contracts.Transactions;
using Microsoft.AspNetCore.Components;

namespace FinanceTracker.Tests.Unit.Client.State;

public class PageStateJsonContextTests
{
    [Test]
    public async Task Context_HasEveryPersistedType()
    {
        // Arrange, a type left out still works through reflection, only slower, so nothing else would notice
        List<Type> persisted = PageAssemblies()
            .SelectMany(static x => x.GetTypes())
            .Where(static x => typeof(IComponent).IsAssignableFrom(x))
            .SelectMany(static x => x.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            .Where(static x => x.GetCustomAttribute<PersistentStateAttribute>() is not null)
            .Select(static x => x.PropertyType)
            .Distinct()
            .ToList();

        // Act
        List<string> missing = persisted
            .Where(static x => PageStateJsonContext.Default.GetTypeInfo(x) is null)
            .Select(static x => x.ToString())
            .Order(StringComparer.Ordinal)
            .ToList();

        // Assert, and that the pages were found, so an empty list means none are missing
        using (Assert.Multiple())
        {
            await Assert.That(persisted).Count().IsGreaterThan(30);
            await Assert.That(missing).IsEmpty();
        }
    }

    [Test]
    public async Task Serializer_ReadsBackWhatItWrote()
    {
        // Arrange
        PageStateSerializer<DashboardData> serializer = new();
        DashboardData data = new()
        {
            FromDate = new DateTime(2026, 10, 1),
            ToDate = new DateTime(2026, 10, 5),
            TrendIn = 0.25m,
            Transactions =
            [
                new Transaction
                {
                    TransactionId = Guid.NewGuid(),
                    Description = "Example shop",
                    TransactionType = "DEBIT",
                    TransactionCategory = "PURCHASE",
                    Amount = -12.34m,
                    Currency = "GBP",
                    TransactionTime = new DateTime(2026, 10, 2, 9, 30, 0, DateTimeKind.Utc),
                    Pending = false,
                    Tags = ["Groceries"]
                }
            ]
        };

        ArrayBufferWriter<byte> written = new();

        // Act
        serializer.Persist(data, written);
        DashboardData read = serializer.Restore(new ReadOnlySequence<byte>(written.WrittenMemory));

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(read.FromDate).IsEqualTo(data.FromDate);
            await Assert.That(read.ToDate).IsEqualTo(data.ToDate);
            await Assert.That(read.TrendIn).IsEqualTo(0.25m);
            await Assert.That(read.Transactions).Count().IsEqualTo(1);
            await Assert.That(read.Transactions[0].Amount).IsEqualTo(-12.34m);
        }
    }

    /// <summary>
    /// The assemblies with pages, the app's and the AI module's when it's built in.
    /// </summary>
    private static IEnumerable<Assembly> PageAssemblies()
    {
        yield return typeof(DashboardData).Assembly;
#if FINTRACK_AI
        yield return typeof(FinanceTracker.Ai.Client.AiPage).Assembly;
#endif
    }
}
