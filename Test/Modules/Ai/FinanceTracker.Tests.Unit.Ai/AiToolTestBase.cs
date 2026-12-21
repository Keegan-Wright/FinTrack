using System.Text.Json;
using FinanceTracker.Ai.Tools;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Infrastructure.Common.Accounts;
using FinanceTracker.Tests.Unit.Shared;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace FinanceTracker.Tests.Unit.Ai;

/// <summary>
/// Calls tools the way a model does, by name with JSON arguments, against substitute services.
/// </summary>
public abstract class AiToolTestBase
{
    protected static readonly DateTime Now = new(2026, 6, 15, 12, 0, 0, DateTimeKind.Utc);

    protected AiTools Tools { get; } = new();

    protected ServiceCollection Services { get; } = new();

    /// <summary>
    /// Reads the user's accounts, none unless a test gives some.
    /// </summary>
    protected IAccountReader AccountReader { get; } = Substitute.For<IAccountReader>();

    protected AiToolTestBase()
    {
        HasAccounts();
        AccountReader.GetRegularPaymentsAsync(Arg.Any<CancellationToken>()).Returns(_ => []);
        Services.AddSingleton(AccountReader);
        // Real, over whatever services a test gives
        Services.AddScoped<IFilterCheck, FilterCheck>();
        Services.AddSingleton(Substitute.For<ITransactionsService>());
        // Days start at midnight UTC, so date filters are easy to read
        Services.AddSingleton<TimeProvider>(new FixedTimeProvider(Now, TimeZoneInfo.Utc));
        // No public address, so links are paths
        Services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        Services.AddSingleton<PageLinks>();
    }

    /// <summary>
    /// Gives the user these accounts.
    /// </summary>
    protected void HasAccounts(params AccountInfo[] accounts) =>
        AccountReader.GetAccountsAsync(Arg.Any<CancellationToken>()).Returns(_ => accounts.ToList());

    /// <summary>
    /// An account with a bank.
    /// </summary>
    protected static AccountInfo Account(string name, string bank, Guid? connectionId = null) => new()
    {
        Id = Guid.NewGuid(),
        ConnectionId = connectionId ?? Guid.NewGuid(),
        Name = name,
        Bank = bank,
        IsCard = false,
        Type = "TRANSACTION",
        Currency = "GBP"
    };

    protected AIFunction Tool(string name) => Tools.Functions.Single(x => x.Name == name);

    protected async Task<JsonElement> CallAsync(string name, object? arguments = null)
    {
        await using ServiceProvider provider = Services.BuildServiceProvider();
        await using AsyncServiceScope scope = provider.CreateAsyncScope();

        Dictionary<string, object?> values = [];

        if (arguments is not null)
        {
            JsonElement json = JsonSerializer.SerializeToElement(arguments, AiTools.SerializerOptions);

            foreach (JsonProperty property in json.EnumerateObject())
            {
                values[property.Name] = property.Value;
            }
        }

        AIFunctionArguments functionArguments = new(values) { Services = scope.ServiceProvider };
        object? result = await Tool(name).InvokeAsync(functionArguments);

        return JsonSerializer.SerializeToElement(result, AiTools.SerializerOptions);
    }
}
