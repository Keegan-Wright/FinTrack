using Bunit;
using FinanceTracker.Client.Common;
using FinanceTracker.Client.Components.PayPeriods;
using FinanceTracker.Contracts.PayPeriods;
using FinanceTracker.Contracts.Services;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using NSubstitute;

namespace FinanceTracker.Tests.Unit.Client.PayPeriods;

public class YourPayLineTests : ComponentTestBase
{
    private readonly IPayPeriodsService _payPeriodsService = Substitute.For<IPayPeriodsService>();

    public YourPayLineTests() => Services.AddSingleton(_payPeriodsService);

    [Test]
    public async Task Render_NoPayYet_SaysWhenItWillAndOffersNothing()
    {
        // Act
        IRenderedComponent<YourPayLine> cut = Render(YourPays.NoneYet(2026, 11));

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(cut.Markup).Contains("Once your pay has come in three months running");
            await Assert.That(cut.FindAll("button")).IsEmpty();
        }
    }

    [Test]
    public async Task Render_FromPayToPay_SaysWhoPaysAndWhen()
    {
        // Arrange
        using CultureScope culture = new();

        // Act
        IRenderedComponent<YourPayLine> cut = Render(YourPays.FromPayToPay());

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(cut.Markup)
                .Contains("From pay to pay: ACME LTD · £2,400.00 into Main on the last working day of the month.");

            await Assert.That(Buttons(cut)).IsEquivalentTo(["Choose another income", "Use calendar months"]);
        }
    }

    [Test]
    [Arguments(false, "Use calendar months", false)]
    [Arguments(true, "Use pay periods", true)]
    public async Task Click_Switching_SavesWhichToUseAndHandsBackThePay(bool off, string button, bool payPeriods)
    {
        // Arrange
        YourPay switched = YourPays.FromPayToPay(!off);
        _payPeriodsService.TurnOnAsync(Arg.Any<CancellationToken>()).Returns(switched);
        _payPeriodsService.TurnOffAsync(Arg.Any<CancellationToken>()).Returns(switched);
        YourPay? handedBack = null;
        Render<MudSnackbarProvider>();

        IRenderedComponent<YourPayLine> cut = Render<YourPayLine>(p => p
            .AddCascadingValue(new ApplicationState())
            .Add(x => x.Pay, YourPays.FromPayToPay(off))
            .Add(x => x.OnChanged, (YourPay pay) => handedBack = pay));

        // Act
        await cut.InvokeAsync(() => cut.FindAll("button").Single(x => x.TextContent.Trim() == button).Click());

        // Assert
        using (Assert.Multiple())
        {
            await _payPeriodsService.Received(payPeriods ? 1 : 0).TurnOnAsync(Arg.Any<CancellationToken>());
            await _payPeriodsService.Received(payPeriods ? 0 : 1).TurnOffAsync(Arg.Any<CancellationToken>());
            await Assert.That(handedBack).IsEqualTo(switched);
        }
    }

    private IRenderedComponent<YourPayLine> Render(YourPay pay) => Render<YourPayLine>(p => p.Add(x => x.Pay, pay));

    private static List<string> Buttons(IRenderedComponent<YourPayLine> cut) =>
        cut.FindAll("button").Select(static x => x.TextContent.Trim()).ToList();
}
