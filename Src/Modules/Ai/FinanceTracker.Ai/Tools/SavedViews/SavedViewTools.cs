using System.ComponentModel;
using FinanceTracker.Contracts.SavedViews;
using FinanceTracker.Contracts.Transactions;

namespace FinanceTracker.Ai.Tools.SavedViews;

/// <summary>
/// Tools for the user's saved views, the transaction filters they keep to open again.
/// </summary>
/// <param name="filterCheck">Checks the tags, accounts and banks asked for.</param>
/// <param name="pageLinks">Makes the links to the pages its results open.</param>
public sealed class SavedViewTools(IFilterCheck filterCheck, PageLinks pageLinks)
{
    /// <summary>
    /// Goes with a drafted view.
    /// </summary>
    private const string DraftNote =
        "Nothing is saved. The user opens the link to see the transactions it keeps to, and saves it as a view " +
        "there if they want it, under this name or another. Saved, it's on the transactions page and can be pinned " +
        "to the dashboard.";

    /// <summary>
    /// A saved view drafted from what the user asked for, opened on the transactions page for them to check and
    /// save.
    /// </summary>
    /// <param name="name">The view's name.</param>
    /// <param name="text">Text in the description.</param>
    /// <param name="period">Dates relative to today.</param>
    /// <param name="from">The first day.</param>
    /// <param name="to">The last day.</param>
    /// <param name="accountIds">The accounts.</param>
    /// <param name="banks">The banks.</param>
    /// <param name="tags">The tags.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    [AiTool("draft_saved_view")]
    [Description("Drafts a saved view, a set of transaction filters the user can open again and pin to their " +
        "dashboard, from what they ask for, e.g. eating out over the last 3 months. Nothing is saved, the result " +
        "links to the transactions page with the filters on for the user to check and save.")]
    public async Task<object> DraftSavedViewAsync(
        [Description("The view's name, short, e.g. Eating out.")] string name,
        [Description(ToolText.Text)] string? text = null,
        [Description("Dates that move with today, so the view stays current: last-30-days, this-month, " +
            "last-month, last-3-months, this-year, this-tax-year or last-tax-year. Use this rather than from and " +
            "to unless the user wants fixed dates. Leave out for all dates.")] string? period = null,
        [Description("A fixed first day, as yyyy-MM-dd. Leave out for no start.")] DateOnly? from = null,
        [Description("A fixed last day, as yyyy-MM-dd. Leave out for no end.")] DateOnly? to = null,
        [Description(ToolText.AccountIds)] List<Guid>? accountIds = null,
        [Description(ToolText.Banks)] List<string>? banks = null,
        [Description("Only transactions with one of these tags, from list_tags. Leave out for all.")]
        List<string>? tags = null,
        CancellationToken cancellationToken = default)
    {
        string? problem = ProblemWith(name, period, from, to);
        if (problem is not null)
        {
            return new ToolRefusal($"{problem}, so nothing was drafted.");
        }

        CheckedFilters checkedFilters =
            await filterCheck.CheckAsync(new AskedFilters(tags, accountIds, banks), cancellationToken);
        if (checkedFilters.Refusal is { } refusal)
        {
            return refusal;
        }

        TransactionFilterLink filters = new()
        {
            Period = string.IsNullOrWhiteSpace(period) ? null : period.Trim(),
            From = from,
            To = to,
            AccountIds = checkedFilters.AccountIds ?? [],
            Tags = checkedFilters.Tags ?? [],
            Text = string.IsNullOrWhiteSpace(text) ? null : text.Trim()
        };
        if (filters.IsEmpty)
        {
            return new ToolRefusal("A view needs at least one filter, so nothing was drafted. Give it the text, " +
                "dates, accounts, banks or tags the user asked for.");
        }

        string trimmed = name.Trim();
        string link = pageLinks.For(
            $"{ToolLinks.Transactions}?{SaveSavedView.DraftNameParameter}={Uri.EscapeDataString(trimmed)}" +
            filters.Write());
        return new SavedViewDrafted(trimmed, Describe(filters, checkedFilters), DraftNote, link,
            "Check and save the view");
    }

    /// <summary>
    /// What's wrong with the name or dates asked for, null when nothing is.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <param name="period">The dates relative to today.</param>
    /// <param name="from">The first day.</param>
    /// <param name="to">The last day.</param>
    private static string? ProblemWith(string name, string? period, DateOnly? from, DateOnly? to)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > SaveSavedView.MaxNameLength)
        {
            return $"name has to be given, up to {SaveSavedView.MaxNameLength} characters";
        }

        if (string.IsNullOrWhiteSpace(period))
        {
            return null;
        }

        if (!TransactionFilterPeriods.All.Contains(period.Trim()))
        {
            return $"period has to be one of {string.Join(", ", TransactionFilterPeriods.All)}";
        }

        if (from is not null || to is not null)
        {
            return "period can't go with from or to, give one or the other";
        }

        return null;
    }

    /// <summary>
    /// The filters, in words.
    /// </summary>
    /// <param name="filters">The filters.</param>
    /// <param name="checkedFilters">The tags and accounts, by name.</param>
    private static List<string> Describe(TransactionFilterLink filters, CheckedFilters checkedFilters)
    {
        List<string> words = [];
        if (filters.Period is { } period)
        {
            words.Add($"Dates: {period}");
        }

        if (filters.From is { } first)
        {
            words.Add($"From {first:yyyy-MM-dd}");
        }

        if (filters.To is { } last)
        {
            words.Add($"To {last:yyyy-MM-dd}");
        }

        if (filters.Text is { } text)
        {
            words.Add($"Description has {text}");
        }

        if (filters.Tags.Count > 0)
        {
            words.Add($"Tags: {string.Join(", ", filters.Tags)}");
        }

        if (checkedFilters.AccountNames is { Count: > 0 } accounts)
        {
            words.Add($"Accounts: {string.Join(", ", accounts)}");
        }

        return words;
    }
}
