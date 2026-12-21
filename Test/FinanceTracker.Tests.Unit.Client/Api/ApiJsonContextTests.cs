using System.Reflection;
using System.Text.Json;
using FinanceTracker.Contracts.Api;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Contracts.Transactions;

namespace FinanceTracker.Tests.Unit.Client.Api;

public class ApiJsonContextTests
{
    [Test]
    public async Task Context_HasEveryTypeTheServicesSendOrReturn()
    {
        // Arrange, a type left out still works through reflection, only slower, so nothing else would notice
        List<Type> services = typeof(IAccountService).Assembly.GetExportedTypes()
            .Where(static x => x.IsInterface && x.Namespace == typeof(IAccountService).Namespace)
            .ToList();

        // Act
        List<Type> sent = services
            .SelectMany(static x => x.GetMethods())
            .SelectMany(SentOrReturned)
            .Distinct()
            .ToList();

        List<string> missing = sent
            .Where(static x => ApiJsonContext.Default.GetTypeInfo(x) is null)
            .Select(static x => x.FullName!)
            .Order(StringComparer.Ordinal)
            .ToList();

        // Assert, and that the services were found, so an empty list means none are missing
        using (Assert.Multiple())
        {
            await Assert.That(sent).Count().IsGreaterThan(80);
            await Assert.That(missing).IsEmpty();
        }
    }

    [Test]
    public async Task Options_ReadTheWebNaming()
    {
        // Arrange
        const string json = """{"fromDate":"2026-01-01T00:00:00Z","accountIds":[]}""";

        // Act
        FilterTransactions? filter = JsonSerializer.Deserialize<FilterTransactions>(json, ApiJson.Options);

        // Assert
        await Assert.That(filter!.FromDate).IsEqualTo(new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc));
    }

    /// <summary>
    /// The types a service method sends as a body or gets back, the items of a list or stream rather than the list.
    /// Route and query values, e.g. ids and dates, aren't JSON bodies and are left out.
    /// </summary>
    private static IEnumerable<Type> SentOrReturned(MethodInfo method)
    {
        IEnumerable<Type> parameters = method.GetParameters().Select(static x => x.ParameterType);

        return parameters.Append(method.ReturnType).Select(Unwrap).Where(IsBody);
    }

    private static Type Unwrap(Type type)
    {
        Type current = Nullable.GetUnderlyingType(type) ?? type;

        while (current.IsGenericType && current.GetGenericArguments().Length == 1)
        {
            current = current.GetGenericArguments()[0];
        }

        return current;
    }

    private static bool IsBody(Type type) =>
        type is { IsPrimitive: false, IsEnum: false, IsInterface: false, IsGenericParameter: false } &&
        !typeof(Delegate).IsAssignableFrom(type) &&
        type.Namespace?.StartsWith("FinanceTracker.Contracts", StringComparison.Ordinal) == true;
}
