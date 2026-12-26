using FinanceTracker.Contracts.Assets;
using FinanceTracker.Contracts.NetWorth;
using FinanceTracker.Infrastructure.Exports.Pdf;
using QuestPDF.Fluent;
using QuestPDF.Infrastructure;
using static FinanceTracker.Infrastructure.Exports.Pdf.PdfFormat;
using static FinanceTracker.Infrastructure.Exports.Pdf.PdfTheme;

namespace FinanceTracker.Infrastructure.NetWorth;

/// <summary>
/// The Looking ahead tab as a PDF. The figures at the target age, every few years on the way, the goal and
/// withdrawals, what it assumes and the debts paid off.
/// </summary>
public sealed class ProjectionDocument : FinTrackDocument
{
    /// <summary>
    /// How many years apart the rows of the table are.
    /// </summary>
    private const int YearsApart = 5;

    private const float AgeWidth = 50;
    private const float AmountWidth = 90;

    private readonly NetWorthProjection _projection;
    private readonly ProjectionWhatIf _whatIf;

    /// <param name="projection">The projection.</param>
    /// <param name="whatIf">The what if it was made with, <see cref="ProjectionWhatIf.None"/> for none.</param>
    /// <param name="madeOn">The day it's made.</param>
    public ProjectionDocument(NetWorthProjection projection, ProjectionWhatIf whatIf, DateOnly madeOn)
        : base(madeOn)
    {
        _projection = projection;
        _whatIf = whatIf;
    }

    /// <inheritdoc/>
    protected override string Title => "Looking ahead";

    /// <inheritdoc/>
    protected override string Covers
    {
        get
        {
            if (_projection.Points.Count == 0)
            {
                return $"To {_projection.TargetAge}";
            }

            return $"From {_projection.Points[0].Age} to {_projection.Points[^1].Age}";
        }
    }

    /// <inheritdoc/>
    protected override string CoversDetail
    {
        get
        {
            string? whatIf = WhatIf();

            if (whatIf is null)
            {
                return "In today's money";
            }

            return $"In today's money, with {whatIf}";
        }
    }

    /// <inheritdoc/>
    protected override void ComposeContent(IContainer container)
    {
        if (_projection.NeedsBornIn)
        {
            container.EmptyNote("Set the month you were born on the Looking ahead tab to see where you're heading.");

            return;
        }

        if (_projection.IsPastTargetAge || _projection.Points.Count == 0)
        {
            container.EmptyNote($"You're already {_projection.TargetAge} or older. Choose a later age to look " +
                "ahead to.");

            return;
        }

        container.Column(column =>
        {
            column.Spacing(20);
            column.Item().Element(ComposeSummary);

            column.Item().Component(new PdfSection("Over time",
                $"{_projection.RangeInTen} in 10 simulated runs end up between lower and higher", ComposeAges));

            if (_projection.Breakdown is { } breakdown)
            {
                column.Item().ShowEntire().Component(new PdfSection("How it gets there", "In today's money",
                    x => ComposeBreakdown(x, breakdown)));
            }

            if (_projection.Settings.Goal is not null || _projection.Settings.Withdrawals.Count > 0)
            {
                column.Item().ShowEntire().Component(new PdfSection("Goal and withdrawals", "In today's money",
                    ComposePlans));
            }

            column.Item().ShowEntire().Component(new PdfSection("What it assumes", null, ComposeAssumptions));

            if (_projection.Payoffs.Count > 0)
            {
                column.Item().ShowEntire().Component(new PdfSection("Debts paid off",
                    "On their monthly payments as they are now", ComposePayoffs));
            }

            column.Item().Text("An estimate, not a prediction. It assumes steady saving, with no tax or pension " +
                "rules.").FontSize(SmallSize).FontColor(TextSecondary);
        });
    }

    /// <summary>
    /// The figures at the target age and the saving a month.
    /// </summary>
    private void ComposeSummary(IContainer container)
    {
        ProjectionPoint end = _projection.Points[^1];

        container.Column(column =>
        {
            column.Item().Row(row =>
            {
                row.Spacing(10);
                row.RelativeItem().Component(new SummaryTile($"At {end.Age}", end.Middle, NetColour(end.Middle)));

                if (_projection.HasHome)
                {
                    row.RelativeItem().Component(new SummaryTile("Without your home", end.WithoutHome,
                        NetColour(end.WithoutHome)));
                }

                row.RelativeItem().Component(new SummaryTile("Saved in cash a month", _projection.MonthlySaving,
                    NetColour(_projection.MonthlySaving)));
            });

            column.Item().PaddingTop(8).Text($"{Money(end.Low)} to {Money(end.High)} in " +
                $"{_projection.RangeInTen} of 10 simulated runs. {SavingFrom()}.")
                .FontSize(SmallSize).FontColor(TextSecondary);
        });
    }

    /// <summary>
    /// The figures every few years and at the target age.
    /// </summary>
    private void ComposeAges(IContainer container) => container.Table(table =>
    {
        table.ColumnsDefinition(columns =>
        {
            columns.ConstantColumn(AgeWidth);
            columns.RelativeColumn();
            columns.ConstantColumn(AmountWidth);
            columns.ConstantColumn(AmountWidth);
            columns.ConstantColumn(AmountWidth);

            if (_projection.HasHome)
            {
                columns.ConstantColumn(AmountWidth);
            }
        });

        table.Header(header =>
        {
            header.Cell().TableHeaderCell("Age");
            header.Cell().TableHeaderCell("Year");
            header.Cell().TableHeaderCell("Lower", alignRight: true);
            header.Cell().TableHeaderCell("Net worth", alignRight: true);
            header.Cell().TableHeaderCell("Higher", alignRight: true);

            if (_projection.HasHome)
            {
                header.Cell().TableHeaderCell("Without home", alignRight: true);
            }
        });

        foreach (ProjectionPoint point in EveryFewYears())
        {
            table.Cell().TableCell().Text(point.Age.ToString(Culture));
            table.Cell().TableCell().Text(point.On.Year.ToString(Culture));
            table.Cell().TableCell().AlignRight().Text(Money(point.Low)).FontColor(TextSecondary);
            table.Cell().TableCell().AlignRight().Text(Money(point.Middle)).SemiBold();
            table.Cell().TableCell().AlignRight().Text(Money(point.High)).FontColor(TextSecondary);

            if (_projection.HasHome)
            {
                table.Cell().TableCell().AlignRight().Text(Money(point.WithoutHome));
            }
        }
    });

    /// <summary>
    /// What takes net worth from today's to the target age's.
    /// </summary>
    /// <param name="container">Where it goes.</param>
    /// <param name="breakdown">The parts.</param>
    private void ComposeBreakdown(IContainer container, ProjectionBreakdown breakdown) => container.Table(table =>
    {
        table.ColumnsDefinition(columns =>
        {
            columns.RelativeColumn();
            columns.ConstantColumn(AmountWidth);
        });

        table.Cell().TableCell().Text("Net worth today");
        table.Cell().TableCell().AlignRight().Text(Money(breakdown.Today));

        foreach (ProjectionPart part in breakdown.Parts())
        {
            table.Cell().TableCell().Text(part.Name);
            table.Cell().TableCell().AlignRight().Text(Money(part.Amount));
        }

        table.Cell().TableCell().Text($"At {_projection.TargetAge}").SemiBold();
        table.Cell().TableCell().AlignRight().Text(Money(breakdown.End)).SemiBold();
    });

    /// <summary>
    /// The goal with the chance of it, then each withdrawal.
    /// </summary>
    private void ComposePlans(IContainer container) => container.Table(table =>
    {
        table.ColumnsDefinition(columns =>
        {
            columns.RelativeColumn(2);
            columns.ConstantColumn(AgeWidth);
            columns.ConstantColumn(AmountWidth);
            columns.RelativeColumn(3);
        });

        table.Header(header =>
        {
            header.Cell().TableHeaderCell("Plan");
            header.Cell().TableHeaderCell("Age");
            header.Cell().TableHeaderCell("Amount", alignRight: true);
            header.Cell().TableHeaderCell("What happens", alignRight: true);
        });

        if (_projection.Settings.Goal is { } goal)
        {
            string name = goal.LeavesHomeOut ? "Goal, without your home" : "Goal";
            AddPlan(table, name, goal.Age, goal.Amount, GoalChance(goal));
        }

        foreach (ProjectionWithdrawal withdrawal in _projection.Settings.Withdrawals)
        {
            AddPlan(table, withdrawal.Name, withdrawal.Age, withdrawal.Amount, WhatHappens(withdrawal));
        }
    });

    /// <summary>
    /// A row of the plans.
    /// </summary>
    /// <param name="table">The table.</param>
    /// <param name="name">What it's called.</param>
    /// <param name="age">The age it's for.</param>
    /// <param name="amount">How much.</param>
    /// <param name="outcome">What happens then.</param>
    private static void AddPlan(TableDescriptor table, string name, int age, decimal amount, string outcome)
    {
        table.Cell().TableCell().Text(name);
        table.Cell().TableCell().Text(age.ToString(Culture));
        table.Cell().TableCell().AlignRight().Text(Money(amount));
        table.Cell().TableCell().AlignRight().Text(outcome);
    }

    /// <summary>
    /// The chance of the goal, or why there's none.
    /// </summary>
    /// <param name="goal">The goal.</param>
    private string GoalChance(ProjectionGoal goal)
    {
        if (_projection.GoalInTen is { } inTen)
        {
            return ProjectionOdds.Text(inTen);
        }

        return _projection.LeftOut(goal.Age) ?? string.Empty;
    }

    /// <summary>
    /// Where a withdrawal comes from and goes, or why it's left out.
    /// </summary>
    /// <param name="withdrawal">The withdrawal.</param>
    private string WhatHappens(ProjectionWithdrawal withdrawal)
    {
        if (_projection.LeftOut(withdrawal.Age) is { } leftOut)
        {
            return leftOut;
        }

        string from = KindName(withdrawal.TakenFrom).ToLower(Culture);

        return withdrawal.IsKeptAsCash ? $"Moved from {from} to cash" : $"Spent from {from}";
    }

    /// <summary>
    /// Inflation, the growth rates, the saving and what's done with a paid off debt's payments.
    /// </summary>
    private void ComposeAssumptions(IContainer container) => container.Table(table =>
    {
        ProjectionSettings settings = _projection.Settings;

        table.ColumnsDefinition(columns =>
        {
            columns.RelativeColumn();
            columns.RelativeColumn();
        });

        List<(string Name, string Value)> rows =
        [
            ("Inflation", Percent(settings.Inflation)),
            .. settings.GrowthRates.Select(static x => (KindName(x.Kind), Growth(x))),
            ("Saved in cash a month", Money(_projection.MonthlySaving)),
            ("Added to assets a month", IntoAssets()),
            ("A debt's payments once it's paid off", settings.AddFreedPayments ? "Saved" : "Not saved")
        ];

        foreach ((string name, string value) in rows)
        {
            table.Cell().TableCell().Text(name);
            table.Cell().TableCell().AlignRight().Text(value);
        }
    });

    /// <summary>
    /// The debts paid off on the way, with the month and the user's age then.
    /// </summary>
    private void ComposePayoffs(IContainer container) => container.Table(table =>
    {
        DateOnly bornIn = _projection.Settings.BornIn!.Value;

        table.ColumnsDefinition(columns =>
        {
            columns.RelativeColumn(3);
            columns.RelativeColumn(2);
        });

        table.Header(header =>
        {
            header.Cell().TableHeaderCell("Debt");
            header.Cell().TableHeaderCell("Paid off", alignRight: true);
        });

        foreach (ProjectionPayoff payoff in _projection.Payoffs)
        {
            table.Cell().TableCell().Text(payoff.Name);
            table.Cell().TableCell().AlignRight()
                .Text($"{payoff.On.ToString("MMM yyyy", Culture)}, at {AgeOn(bornIn, payoff.On)}");
        }
    });

    /// <summary>
    /// The first point, every few years after and the last.
    /// </summary>
    private List<ProjectionPoint> EveryFewYears()
    {
        int first = _projection.Points[0].Age;

        List<ProjectionPoint> points = _projection.Points
            .Where(x => (x.Age - first) % YearsApart == 0)
            .DistinctBy(static x => x.Age)
            .ToList();

        if (points[^1].Age != _projection.Points[^1].Age)
        {
            points.Add(_projection.Points[^1]);
        }

        return points;
    }

    /// <summary>
    /// What's added to assets each month and whether it rises, e.g. <c>£350.00, rising with inflation</c>.
    /// </summary>
    private string IntoAssets()
    {
        string added = Money(_projection.MonthlyIntoAssets);

        if (_projection.MonthlyIntoAssets == 0)
        {
            return added;
        }

        return _projection.Settings.AddedRises ? $"{added}, rising with inflation" : $"{added}, staying the same";
    }

    /// <summary>
    /// Where the saving a month comes from.
    /// </summary>
    private string SavingFrom()
    {
        if (_projection.Settings.MonthlySaving is not null)
        {
            return "Saving is the figure you gave";
        }

        if (_projection.WorkedOutSaving is null)
        {
            return "Nothing to work saving out from yet";
        }

        return $"Saving is worked out from your last {_projection.WorkedOutMonths} months";
    }

    /// <summary>
    /// e.g. <c>£200.00 more a month, 2 years later</c>, null without a what if.
    /// </summary>
    private string? WhatIf()
    {
        List<string> parts = [];

        if (_whatIf.ExtraMonthlySaving > 0)
        {
            parts.Add($"{Money(_whatIf.ExtraMonthlySaving)} more a month");
        }
        else if (_whatIf.ExtraMonthlySaving < 0)
        {
            parts.Add($"{Money(-_whatIf.ExtraMonthlySaving)} less a month");
        }

        if (_whatIf.YearsLater != 0)
        {
            int years = Math.Abs(_whatIf.YearsLater);
            string unit = years == 1 ? "year" : "years";
            string way = _whatIf.YearsLater > 0 ? "later" : "earlier";
            parts.Add($"{years} {unit} {way}");
        }

        if (parts.Count == 0)
        {
            return null;
        }

        return string.Join(", ", parts);
    }

    /// <summary>
    /// How a kind grows, e.g. <c>5%, give or take 10%</c>.
    /// </summary>
    /// <param name="rate">The kind's rate and swing.</param>
    private static string Growth(ProjectionGrowthRate rate)
    {
        string growth = GrowthRate(rate.Rate);

        if (rate.Swing is not { } swing || swing == 0)
        {
            return growth;
        }

        return $"{growth}, give or take {Percent(swing)}";
    }

    /// <summary>
    /// A rate as e.g. <c>5%</c>, or that it follows inflation.
    /// </summary>
    /// <param name="rate">The rate, null to follow inflation.</param>
    private static string GrowthRate(decimal? rate)
    {
        if (rate is null)
        {
            return "Follows inflation";
        }

        return Percent(rate.Value);
    }

    /// <summary>
    /// e.g. <c>2.5%</c>.
    /// </summary>
    /// <param name="rate">The rate, in percent.</param>
    private static string Percent(decimal rate) => $"{rate.ToString("0.##", Culture)}%";

    /// <summary>
    /// What a growth rate is for, the way the Looking ahead tab names it.
    /// </summary>
    /// <param name="kind">The kind of asset.</param>
    private static string KindName(AssetKind kind)
    {
        if (kind == AssetKind.Cash)
        {
            return "Cash and accounts";
        }

        return kind.ToString();
    }

    /// <summary>
    /// The user's age in whole years in a month.
    /// </summary>
    /// <param name="bornIn">The month they were born.</param>
    /// <param name="on">The month.</param>
    private static int AgeOn(DateOnly bornIn, DateOnly on)
    {
        int age = on.Year - bornIn.Year;

        if (on.Month < bornIn.Month)
        {
            age--;
        }

        return age;
    }
}
