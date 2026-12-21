using FinanceTracker.Domain.EmergencyPacks;
using FinanceTracker.Infrastructure.Exports.Pdf;
using QuestPDF.Fluent;
using QuestPDF.Infrastructure;
using static FinanceTracker.Infrastructure.Exports.Pdf.PdfTheme;

namespace FinanceTracker.Infrastructure.EmergencyPacks;

/// <summary>
/// The "if something happens to me" pack as a PDF, for a partner or executor. Who to contact and what the user
/// wrote first, then where each account, asset, renewal, debt and bill is, each saying whose it is when it's joint or
/// someone else's.
/// </summary>
internal sealed class EmergencyPackDocument : FinTrackDocument
{
    private readonly EmergencyPackContent _content;

    /// <param name="content">What goes in it.</param>
    public EmergencyPackDocument(EmergencyPackContent content) : base(content.MadeOn) => _content = content;

    /// <inheritdoc/>
    protected override string Title => "If something happens to me";

    /// <inheritdoc/>
    protected override string Covers => _content.Owner;

    /// <inheritdoc/>
    protected override string CoversDetail => "Where everything is and who to contact";

    /// <inheritdoc/>
    protected override void ComposeContent(IContainer container)
    {
        container.Column(column =>
        {
            column.Spacing(20);

            column.Item().Component(new NotesPanel("About this pack",
            [
                "It lists who each account, policy and bill is with and how to find it. It never holds passwords " +
                "or full account numbers.",
                "Balances and values are left out, as they change. Ask each bank or provider for them.",
                "Keep it somewhere safe and make a new one every 6 months, as things change."
            ]));

            column.Item().Component(new PdfSection("People to contact", null, ComposeContacts));
            column.Item().Component(new PdfSection("Anything else to know", null, ComposeNotes));
            column.Item().Component(Section("Accounts", "Bank accounts and cards", _content.Accounts,
                "No accounts."));
            column.Item().Component(Section("Assets", "Property, pensions, investments and the like",
                _content.Assets, "No assets."));
            column.Item().Component(Section("Renewals", "Insurance, MOTs, passports and the like, soonest first",
                _content.Renewals, "No renewals."));
            column.Item().Component(Section("Debts", "Loans, mortgages and cards owed on", _content.Debts,
                "No debts."));
            column.Item().Component(Section("Bills", "What's paid regularly, to cancel or move", _content.Bills,
                "No bills."));
        });
    }

    /// <summary>
    /// The people to contact, each with who they are and how to reach them.
    /// </summary>
    /// <param name="container">Where they go.</param>
    private void ComposeContacts(IContainer container)
    {
        if (_content.Contacts.Count == 0)
        {
            container.EmptyNote("No one added.");

            return;
        }

        container.Table(table =>
        {
            table.ColumnsDefinition(columns =>
            {
                columns.RelativeColumn(3);
                columns.RelativeColumn(3);
                columns.RelativeColumn(3);
                columns.RelativeColumn(4);
            });

            table.Header(header =>
            {
                header.Cell().TableHeaderCell("Name");
                header.Cell().TableHeaderCell("Who they are");
                header.Cell().TableHeaderCell("Phone");
                header.Cell().TableHeaderCell("Email");
            });

            foreach (PackContact contact in _content.Contacts)
            {
                table.Cell().TableCell().Text(contact.Name).SemiBold();
                table.Cell().TableCell().Text(contact.Role ?? string.Empty);
                table.Cell().TableCell().Text(contact.Phone ?? string.Empty);
                table.Cell().TableCell().Text(contact.Email ?? string.Empty);
            }
        });
    }

    /// <summary>
    /// What the user wrote, as they wrote it.
    /// </summary>
    /// <param name="container">Where it goes.</param>
    private void ComposeNotes(IContainer container)
    {
        if (_content.Notes is null)
        {
            container.EmptyNote("Nothing added.");

            return;
        }

        container.Text(_content.Notes);
    }

    /// <summary>
    /// A section listing <paramref name="rows"/>, or saying there are none.
    /// </summary>
    /// <param name="title">The section's title.</param>
    /// <param name="caption">What's in it.</param>
    /// <param name="rows">Its rows.</param>
    /// <param name="none">What it says when there are none.</param>
    private static PdfSection Section(string title, string caption, IReadOnlyList<PackRow> rows, string none) =>
        new(title, caption, container => ComposeRows(container, rows, none));

    /// <summary>
    /// The rows as a table of name, who it's with, details and whose it is.
    /// </summary>
    /// <param name="container">Where they go.</param>
    /// <param name="rows">The rows.</param>
    /// <param name="none">What it says when there are none.</param>
    private static void ComposeRows(IContainer container, IReadOnlyList<PackRow> rows, string none)
    {
        if (rows.Count == 0)
        {
            container.EmptyNote(none);

            return;
        }

        container.Table(table =>
        {
            table.ColumnsDefinition(columns =>
            {
                columns.RelativeColumn(3);
                columns.RelativeColumn(3);
                columns.RelativeColumn(5);
                columns.RelativeColumn(2);
            });

            table.Header(header =>
            {
                header.Cell().TableHeaderCell("Name");
                header.Cell().TableHeaderCell("With");
                header.Cell().TableHeaderCell("Details");
                header.Cell().TableHeaderCell("Whose");
            });

            foreach (PackRow row in rows)
            {
                table.Cell().TableCell().Text(row.Name).SemiBold();
                table.Cell().TableCell().Text(row.With ?? string.Empty);
                table.Cell().TableCell().Text(row.Details ?? string.Empty).FontColor(TextSecondary);
                table.Cell().TableCell().Text(row.Whose ?? "Yours").FontColor(TextSecondary);
            }
        });
    }
}
