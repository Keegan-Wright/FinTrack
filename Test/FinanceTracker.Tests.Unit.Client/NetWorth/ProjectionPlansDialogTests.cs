using AngleSharp.Dom;
using Bunit;
using FinanceTracker.Client.Components.NetWorth;
using FinanceTracker.Contracts.Assets;
using FinanceTracker.Contracts.NetWorth;
using FinanceTracker.Contracts.Validation;
using FluentValidation;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;

namespace FinanceTracker.Tests.Unit.Client.NetWorth;

public class ProjectionPlansDialogTests : ComponentTestBase
{
    private IRenderedComponent<MudDialogProvider> _dialogs = null!;
    private IDialogReference _dialog = null!;

    public ProjectionPlansDialogTests() =>
        Services.AddScoped<IValidator<ProjectionSettings>, ProjectionSettingsValidator>();

    [Test]
    public async Task Save_AGoalAndAWithdrawal_KeepsThemAndTheRest()
    {
        // Arrange
        NetWorthProjection projection = LookingAheadTests.Projection();
        projection.Settings.MonthlySaving = 250m;
        projection.Settings.GrowthRates = [new ProjectionGrowthRate { Kind = AssetKind.Pension, Rate = 5m, Swing = 12m }];
        await OpenAsync(projection);

        await Field("Have a goal").ChangeAsync(new ChangeEventArgs { Value = true });
        await FillAsync("Net worth to have", "500000");
        Button("Add a withdrawal").Click();
        await FillAsync("Name", "House deposit");
        await FillAsync("Amount", "40000");

        // Act
        Button("OK").Click();
        DialogResult? result = await _dialog.Result.WaitAsync(TestTimeouts.Wait);

        // Assert
        ProjectionSettings settings = (ProjectionSettings)result!.Data!;

        using (Assert.Multiple())
        {
            await Assert.That(settings.Goal!.Amount).IsEqualTo(500_000m);
            await Assert.That(settings.Goal.Age).IsEqualTo(67);
            await Assert.That(settings.Withdrawals.Single().Name).IsEqualTo("House deposit");
            await Assert.That(settings.Withdrawals.Single().Amount).IsEqualTo(40_000m);
            await Assert.That(settings.MonthlySaving).IsEqualTo(250m);
            await Assert.That(settings.GrowthRates.Single().Swing).IsEqualTo(12m);
            await Assert.That(projection.Settings.Goal).IsNull();
        }
    }

    [Test]
    public async Task Save_AnEmptyWithdrawal_StaysOpenAndSaysWhatsMissing()
    {
        // Arrange
        await OpenAsync(LookingAheadTests.Projection());
        Button("Add a withdrawal").Click();

        // Act
        Button("OK").Click();

        // Assert
        await _dialogs.WaitForAssertionAsync(() => _dialogs.Find("[role=alert]"), TestTimeouts.Wait);
        string alert = _dialogs.Find("[role=alert]").TextContent;

        using (Assert.Multiple())
        {
            await Assert.That(alert).Contains("Name each withdrawal");
            await Assert.That(alert).Contains("Say how much each withdrawal is");
            await Assert.That(_dialog.Result.IsCompleted).IsFalse();
        }
    }

    [Test]
    public async Task Save_AWithdrawalRemoved_LeavesTheOther()
    {
        // Arrange
        NetWorthProjection projection = LookingAheadTests.Projection();

        projection.Settings.Withdrawals =
        [
            new ProjectionWithdrawal { Name = "Car", Amount = 9_000m, Age = 40 },
            new ProjectionWithdrawal { Name = "House deposit", Amount = 40_000m, Age = 45 }
        ];

        await OpenAsync(projection);

        // Act
        _dialogs.Find("button[aria-label='Remove withdrawal 1']").Click();
        Button("OK").Click();
        DialogResult? result = await _dialog.Result.WaitAsync(TestTimeouts.Wait);

        // Assert
        ProjectionSettings settings = (ProjectionSettings)result!.Data!;
        await Assert.That(settings.Withdrawals.Single().Name).IsEqualTo("House deposit");
    }

    private async Task OpenAsync(NetWorthProjection projection)
    {
        Render<MudPopoverProvider>();
        _dialogs = Render<MudDialogProvider>();
        IDialogService service = Services.GetRequiredService<IDialogService>();
        DialogParameters<ProjectionPlansDialog> parameters = new() { { x => x.Projection, projection } };

        _dialog = await _dialogs.InvokeAsync(() => service.ShowAsync<ProjectionPlansDialog>(null, parameters));
    }

    private Task FillAsync(string label, string value) =>
        Field(label).ChangeAsync(new ChangeEventArgs { Value = value });

    private IElement Field(string label) =>
        _dialogs.FindAll("label")
            .First(x => x.TextContent.Trim() == label)
            .Closest(".mud-input-control")!
            .QuerySelector("input")!;

    private IElement Button(string text) =>
        _dialogs.FindAll("button").Single(x => x.TextContent.Trim() == text);
}
