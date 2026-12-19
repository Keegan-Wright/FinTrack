# FinTrack

A self-hosted personal finance app. FinTrack syncs your bank accounts and cards, and helps you see where your money
goes and plan what's coming.

![The dashboard](Docs/images/dashboard-desktop.png)

<table>
  <tr>
    <td><img src="Docs/images/transactions-desktop.png" alt="Transactions"></td>
    <td><img src="Docs/images/bills-desktop.png" alt="Bills"></td>
    <td><img src="Docs/images/net-worth-desktop.png" alt="Net worth"></td>
  </tr>
  <tr>
    <td><img src="Docs/images/accounts-desktop.png" alt="Accounts from two banks"></td>
    <td><img src="Docs/images/rule-desktop.png" alt="Editing a rule"></td>
    <td><img src="Docs/images/sharing-desktop.png" alt="Choosing what to share"></td>
  </tr>
  <tr>
    <td><img src="Docs/images/dashboard-phone.png" alt="The dashboard on a phone" width="240"></td>
    <td><img src="Docs/images/transactions-phone.png" alt="Transactions on a phone" width="240"></td>
    <td><img src="Docs/images/bills-phone.png" alt="Bills on a phone" width="240"></td>
  </tr>
</table>

## Highlights

- **Bank sync.** UK bank accounts and credit cards through TrueLayer, synced on a schedule.
- **Transfers.** Moves between your own accounts are matched, so they don't count as spending.
- **Rules.** Tag, split and note transactions, mark transfers, and link bills and debts automatically. Preview a rule
  before applying it.
- **Bills and subscriptions.** Standing orders and direct debits become bills, and repeat payments are suggested as
  subscriptions.
- **Budgets.** Monthly limits on your tags, your accounts or both, e.g. a joint account as a whole, with rollover, and following your pay day if you like. One-off budgets for a trip or a project, with what you've saved up for it. See [Budgets](Docs/using/budgets.md).
- **Payday allocation.** Share out each payday's money over your bills, budgets, goals and more, top line first, ticked off as FinTrack sees it move. See [Payday allocation](Docs/using/payday-allocation.md).
- **Savings goals and debts.** Track goals against an account or tags, and see when debts will be paid off.
- **Net worth.** Daily balance history for every account, back-filled from your transactions, plus your home,
  pension and investments as assets. See [Assets](Docs/using/assets.md).
- **Mortgages.** When the deal ends, loan to value and equity against your home, and what overpaying would do. See
  [Mortgages](Docs/using/mortgages.md).
- **Tax year.** Your ISA allowance and savings interest against your Personal Savings Allowance, 6 April to 5 April.
  See [Tax year](Docs/using/tax-year.md).
- **Monthly review.** A look back at each month and year: what stood out, how budgets, goals and debts did, sent to you if you like. See [Monthly review](Docs/using/monthly-review.md).
- **Reports and exports.** Spending reports, PDF statements and a full backup of your data.
- **Notifications.** In the app, by email or by webhook, for late bills, budgets, low balances, large payments and more.
- **Sharing.** Share accounts, tags, rules and bills with your household, and merge a joint account you've both
  connected.
- **Private.** Your data stays on your server and is encrypted at rest. Sign in with your own identity provider if
  you like.

## Tech stack

| Area | Built with |
|---|---|
| App | .NET 11, ASP.NET Core, Blazor WebAssembly, MudBlazor, ApexCharts |
| Data | PostgreSQL, Entity Framework Core, AES-256-GCM column encryption with HKDF-SHA256 derived keys |
| Background jobs | Quartz.NET |
| Open banking | TrueLayer |
| Exports and email | QuestPDF, MailKit |
| AI, in the `-ai` image | Ollama, Microsoft.Extensions.AI, OllamaSharp, the MCP C# SDK, Markdig |
| Running locally | .NET Aspire, Mailpit, Ollama in the AI build |
| Observability | OpenTelemetry |
| Tests | TUnit, bUnit, Playwright, WireMock |

## Getting started

- [Self-hosting](Docs/self-hosting/README.md). Run FinTrack with Docker Compose.
- [Using FinTrack](Docs/using/getting-started.md). Connect your bank and get going.
- [Development](Docs/development/README.md). Run it locally with the Aspire AppHost.

## Contributing

Contributions are welcome. Read the [contributing guide](CONTRIBUTING.md) before opening a pull request, and raise bugs, ideas and
security issues as issues.

## Licence

MIT, see [LICENSE](LICENSE).
