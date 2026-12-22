using System.Text;
using Bunit;
using FinanceTracker.Client.Components.Imports;
using FinanceTracker.Contracts;
using FinanceTracker.Contracts.Imports;
using FinanceTracker.Contracts.Services;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace FinanceTracker.Tests.Unit.Client.Imports;

public class ImportDialogTests : ComponentTestBase
{
    private static readonly ImportAccount Account = new() { Id = Guid.NewGuid(), Name = "Current", Bank = "Example" };
    private static readonly byte[] File = Encoding.UTF8.GetBytes("Date,Who,Amount\n03/12/2026,COFFEE SHOP,-12.50");

    private readonly IImportsService _imports = Substitute.For<IImportsService>();
    private readonly List<ImportOptions?> _asked = [];
    private IRenderedComponent<MudDialogProvider> _dialogs = null!;
    private IRenderedComponent<MudPopoverProvider> _popovers = null!;

    public ImportDialogTests()
    {
        Services.AddSingleton(_imports);

        Services.AddSingleton<TimeProvider>(
            new FixedTimeProvider(new DateTime(2026, 12, 15, 12, 0, 0, DateTimeKind.Utc)));
    }

    [Test]
    public async Task Opened_SaysHowManyAndTheDays_AndListsThem()
    {
        // Arrange
        using CultureScope culture = new();
        Reads(Preview());

        // Act
        await OpenAsync();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(_dialogs.Markup).Contains("Import into Current");
            await Assert.That(_dialogs.Markup).Contains("1 transaction, 3 Dec 2026 to 3 Dec 2026");
            await Assert.That(_dialogs.Markup).Contains("statement.csv, a CSV file");
            await Assert.That(_dialogs.Markup).Contains("COFFEE SHOP");
            await Assert.That(_dialogs.Markup).Contains("The first row names the columns");
            await Assert.That(_asked).IsEquivalentTo(new ImportOptions?[] { null });
        }
    }

    [Test]
    public async Task Opened_TheFirstRowsAreHeadedByTheColumnsAndWhatEachIsReadAs()
    {
        // Arrange
        Reads(Preview());

        // Act
        await OpenAsync();

        // Assert
        List<string> headings = _dialogs.FindAll(".ft-import__sample th")
            .Select(static x => string.Join(" ", x.Children.Select(static y => y.TextContent.Trim())))
            .ToList();

        List<string> cells = _dialogs.FindAll(".ft-import__sample td").Select(static x => x.TextContent).ToList();

        using (Assert.Multiple())
        {
            await Assert.That(headings).IsEquivalentTo(["Day Date", "Description Who", "Amount Amount"]);
            await Assert.That(cells).IsEquivalentTo(["03/12/2026", "COFFEE SHOP", "-12.50"]);
        }
    }

    [Test]
    public async Task SomeAlreadyHere_SaysHowManyAndWhatEachMatched()
    {
        // Arrange
        using CultureScope culture = new();
        ImportPreview preview = Preview();

        Reads(new ImportPreview
        {
            Format = preview.Format,
            Options = preview.Options,
            ColumnNames = preview.ColumnNames,
            DateFormats = preview.DateFormats,
            RowCount = 3,
            AlreadyHereCount = 1,
            PossiblyHereCount = 1,
            Rows =
            [
                Row("COFFEE SHOP", new ImportMatch
                {
                    Kind = ImportMatchKind.Same, Date = new DateOnly(2026, 12, 3), Description = "Coffee Shop Ltd"
                }),
                Row("BOOK SHOP", new ImportMatch
                {
                    Kind = ImportMatchKind.Possible, Date = new DateOnly(2026, 12, 2), Description = "Something"
                }),
                Row("CINEMA", null)
            ]
        });

        // Act
        await OpenAsync();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(_dialogs.Markup).Contains("1 new, 1 already here and 1 possibly here");
            await Assert.That(_dialogs.Markup).Contains("Already here as Coffee Shop Ltd on 3 Dec 2026");
            await Assert.That(_dialogs.Markup).Contains("Possibly here as Something on 2 Dec 2026");
        }
    }

    [Test]
    public async Task Opened_FileInAnotherCurrency_SaysItsAmountsAreTakenAsTheAccounts()
    {
        // Arrange
        using CultureScope culture = new("en-GB");
        ImportPreview preview = Preview();

        Reads(new ImportPreview
        {
            Format = preview.Format,
            Options = preview.Options,
            ColumnNames = preview.ColumnNames,
            SampleLines = preview.SampleLines,
            DateFormats = preview.DateFormats,
            RowCount = preview.RowCount,
            Rows = preview.Rows,
            MoneyOut = preview.MoneyOut,
            Currency = "GBP",
            FileCurrency = "EUR"
        });

        // Act
        await OpenAsync();

        // Assert
        await Assert.That(_dialogs.Markup).Contains(
            "This file is in EUR, but Current is in GBP. Its amounts will be taken as GBP, as money isn't " +
            "converted.");
    }

    [Test]
    public async Task LooksReversed_TurnThemRound_ReadsTheFileAgainTheOtherWay()
    {
        // Arrange
        ImportPreview preview = Preview();

        Reads(new ImportPreview
        {
            Format = preview.Format,
            Options = preview.Options,
            ColumnNames = preview.ColumnNames,
            DateFormats = preview.DateFormats,
            RowCount = preview.RowCount,
            Rows = preview.Rows,
            LooksReversed = true
        });

        await OpenAsync();

        // Act
        await _dialogs.FindAll("button").Single(static x =>
            x.TextContent.Trim() == "Turn them round").ClickAsync(new());

        _dialogs.WaitForState(() => _asked.Count > 1);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(_dialogs.Markup).Contains("Money in and out look the wrong way round.");
            await Assert.That(_asked[1]!.MoneyOutIsPositive).IsTrue();
        }
    }

    [Test]
    public async Task Import_SendsTheFileReadTheSameWay_AndClosesWithWhatItDid()
    {
        // Arrange
        Reads(Preview());
        ImportResult done = new() { ImportId = Guid.NewGuid(), Added = 1 };

        _imports.ImportAsync(Account.Id, "statement.csv", Arg.Any<Stream>(), Arg.Any<ImportOptions?>(), false,
                Arg.Any<CancellationToken>())
            .Returns(done);

        await OpenAsync();

        // Act
        await ButtonAsync("Import 1 transaction");
        _dialogs.WaitForState(() => !_dialogs.Markup.Contains("Import into", StringComparison.Ordinal));

        // Assert
        await _imports.Received(1).ImportAsync(Account.Id, "statement.csv", Arg.Any<Stream>(),
            Arg.Is<ImportOptions?>(x => x != null && x.Description == 1), false, Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task PossiblyHere_SwitchedOn_ImportsThemToo()
    {
        // Arrange
        ImportPreview preview = Preview();

        Reads(new ImportPreview
        {
            Format = preview.Format,
            Options = preview.Options,
            ColumnNames = preview.ColumnNames,
            DateFormats = preview.DateFormats,
            RowCount = 3,
            AlreadyHereCount = 1,
            PossiblyHereCount = 1,
            Rows = preview.Rows
        });

        await OpenAsync();

        // Act
        await _dialogs.FindAll(".mud-switch")
            .Single(static x => x.TextContent.Trim() == "Import the 1 possibly here too")
            .QuerySelector("input")!
            .ChangeAsync(new() { Value = true });

        await ButtonAsync("Import 2 transactions");

        // Assert
        await _imports.Received(1).ImportAsync(Account.Id, "statement.csv", Arg.Any<Stream>(),
            Arg.Any<ImportOptions?>(), true, Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task NothingNew_HasNoImportButton()
    {
        // Arrange
        ImportPreview preview = Preview();

        Reads(new ImportPreview
        {
            Format = preview.Format,
            Options = preview.Options,
            ColumnNames = preview.ColumnNames,
            DateFormats = preview.DateFormats,
            RowCount = 1,
            AlreadyHereCount = 1,
            Rows = preview.Rows
        });

        // Act
        await OpenAsync();

        // Assert
        await Assert.That(_dialogs.FindAll("button").Select(static x => x.TextContent.Trim()))
            .DoesNotContain(static x => x.StartsWith("Import ", StringComparison.Ordinal));
    }

    [Test]
    public async Task ColumnChosen_ReadsTheFileAgainWithIt()
    {
        // Arrange
        Reads(Preview());
        await OpenAsync();

        // Act
        await ChooseAsync("Reference", "Who");

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(_asked).Count().IsEqualTo(2);
            await Assert.That(_asked[1]!.Reference).IsEqualTo(1);
        }
    }

    [Test]
    public async Task DayColumnChosen_AsksForTheDayFormatToBeWorkedOutAgain()
    {
        // Arrange
        Reads(Preview());
        await OpenAsync();

        // Act
        await ChooseAsync("Day", "Amount");

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(_asked[1]!.Date).IsEqualTo(2);
            await Assert.That(_asked[1]!.DateFormat).IsNull();
        }
    }

    [Test]
    public async Task SomeCantBeRead_SaysWhichAndWhy()
    {
        // Arrange
        ImportPreview preview = Preview();

        Reads(new ImportPreview
        {
            Format = preview.Format,
            Options = preview.Options,
            ColumnNames = preview.ColumnNames,
            DateFormats = preview.DateFormats,
            RowCount = preview.RowCount,
            Rows = preview.Rows,
            ProblemCount = 1,
            Problems = [new ImportProblem { Line = 3, Reason = "Its amount can't be read" }]
        });

        // Act
        await OpenAsync();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(_dialogs.Markup).Contains("1 row is left out");
            await Assert.That(_dialogs.Markup).Contains("Row 3 · Its amount can't be read");
        }
    }

    [Test]
    public async Task FileRefused_SaysWhy()
    {
        // Arrange
        _imports.PreviewImportAsync(Account.Id, "statement.csv", Arg.Any<Stream>(), Arg.Any<ImportOptions?>(),
                Arg.Any<CancellationToken>())
            .ThrowsAsync(new RuleBrokenException("The file is empty."));

        // Act
        await OpenAsync();

        // Assert
        await Assert.That(_dialogs.Markup).Contains("The file is empty.");
    }

    private static ImportRow Row(string description, ImportMatch? match) => new()
    {
        Line = 2,
        Date = new DateOnly(2026, 12, 3),
        Description = description,
        Amount = -12.50m,
        Match = match
    };

    private static ImportPreview Preview() => new()
    {
        Format = ImportFormat.Csv,
        Options = new ImportOptions
        {
            HasHeader = true,
            Date = 0,
            Description = 1,
            Amount = 2,
            DateFormat = "dd/MM/yyyy"
        },
        ColumnNames = ["Date", "Who", "Amount"],
        SampleLines = [["Date", "Who", "Amount"], ["03/12/2026", "COFFEE SHOP", "-12.50"]],
        DateFormats = ["dd/MM/yyyy"],
        RowCount = 1,
        Rows =
        [
            new ImportRow { Line = 2, Date = new DateOnly(2026, 12, 3), Description = "COFFEE SHOP", Amount = -12.50m }
        ],
        From = new DateOnly(2026, 12, 3),
        To = new DateOnly(2026, 12, 3),
        MoneyOut = 12.50m
    };

    /// <summary>
    /// The file reads as <paramref name="preview"/> each time, a fresh copy of its options each time as the server
    /// would send, with what it was asked kept.
    /// </summary>
    private void Reads(ImportPreview preview) =>
        _imports.PreviewImportAsync(Account.Id, "statement.csv", Arg.Any<Stream>(), Arg.Any<ImportOptions?>(),
                Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                _asked.Add(Copy(call.ArgAt<ImportOptions?>(3)));
                return new ImportPreview
                {
                    Format = preview.Format,
                    Options = Copy(preview.Options),
                    ColumnNames = preview.ColumnNames,
                    SampleLines = preview.SampleLines,
                    DateFormats = preview.DateFormats,
                    RowCount = preview.RowCount,
                    Rows = preview.Rows,
                    From = preview.From,
                    To = preview.To,
                    MoneyIn = preview.MoneyIn,
                    MoneyOut = preview.MoneyOut,
                    AlreadyHereCount = preview.AlreadyHereCount,
                    PossiblyHereCount = preview.PossiblyHereCount,
                    LooksReversed = preview.LooksReversed,
                    ProblemCount = preview.ProblemCount,
                    Problems = preview.Problems,
                    Currency = preview.Currency,
                    FileCurrency = preview.FileCurrency
                };
            });

    private static ImportOptions? Copy(ImportOptions? options)
    {
        if (options is null)
        {
            return null;
        }

        return new ImportOptions
        {
            HasHeader = options.HasHeader,
            Date = options.Date,
            Description = options.Description,
            Amount = options.Amount,
            MoneyIn = options.MoneyIn,
            MoneyOut = options.MoneyOut,
            Reference = options.Reference,
            Status = options.Status,
            DateFormat = options.DateFormat,
            MoneyOutIsPositive = options.MoneyOutIsPositive
        };
    }

    private async Task OpenAsync()
    {
        _popovers = Render<MudPopoverProvider>();
        _dialogs = Render<MudDialogProvider>();
        IDialogService dialogService = Services.GetRequiredService<IDialogService>();
        DialogParameters<ImportDialog> parameters = new()
        {
            { x => x.Account, Account },
            { x => x.FileName, "statement.csv" },
            { x => x.Content, File }
        };
        await _dialogs.InvokeAsync(() => dialogService.ShowAsync<ImportDialog>(null, parameters));
        _dialogs.WaitForState(() => !_dialogs.Markup.Contains("Reading the file", StringComparison.Ordinal));
    }

    private Task ButtonAsync(string text) =>
        _dialogs.FindAll("button").Single(x => x.TextContent.Trim() == text).ClickAsync(new());

    /// <summary>
    /// Opens the select labelled <paramref name="label"/> and picks <paramref name="choice"/>, as a user would.
    /// </summary>
    private async Task ChooseAsync(string label, string choice)
    {
        AngleSharp.Dom.IElement field = _dialogs.FindAll("label")
            .Single(x => x.TextContent.Trim() == label)
            .Closest(".mud-input-control")!;

        await field.QuerySelector(".mud-input-control-input-container")!.MouseDownAsync(new());

        await _popovers.WaitForElements(".mud-popover-open .mud-list-item")
            .Single(x => x.TextContent.Trim() == choice)
            .ClickAsync(new());

        _dialogs.WaitForState(() => _asked.Count > 1);
    }
}
