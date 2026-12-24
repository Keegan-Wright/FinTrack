# Using FinTrack from AI clients

Where FinTrack runs with AI clients turned on, an AI client you already use can answer questions about your money, e.g. what you spent on
takeaways this year. Clients that support MCP (the Model Context Protocol) connect to FinTrack and read your data
through its tools.

The tools **only read**. A client can never change anything, and it only sees your own data. It sends what it reads to
whichever model the client uses, so only connect clients you trust with your money data.

A client can also draft a rule or a saved view. It gets back a link that opens it in FinTrack, filled in, for you to
check and save. It can't save it itself.

## Setting it up

1. On **Your profile**, turn on **Use AI**. The section then shows FinTrack's MCP address and the settings to copy.
2. Open **API tokens**, press **New token**, and choose **AI clients (MCP)** under **For**. Copy the token.
3. Add the settings to your client, with your token in place of `<your token>`:

```json
{
  "mcpServers": {
    "fintrack": {
      "type": "http",
      "url": "https://fintrack.example.com/mcp",
      "headers": { "Authorization": "Bearer <your token>" }
    }
  }
}
```

Clients name these settings differently, but most take an address and a header.

A token for AI clients only works through MCP, and an API token doesn't work there. It also only works while AI is
turned on for you. Turn it off on **Your profile** and your AI clients are refused until you turn it back on. Expiry, revoking and the emails
when one's made work the same as for [API tokens](api-tokens.md).

## What it can read

| About | What |
|---|---|
| Banks and accounts | Your connected banks and when each needs renewing. Your accounts and cards, with their latest balances and their balances over time. Standing orders and direct debits. |
| Transactions | Searching them by text, dates, bank, account, tag, amount and direction. Their tags, transfers, splits, the bill or debt each pays, and whether it was imported from a file. |
| Spending | Totals, breakdowns and comparisons between periods, for some banks, accounts, tags or a shop only. |
| Insights | The reports page's trends, two months compared by category, needs and wants against your split, places, inflation and spending by day. Your health figures from the dashboard. |
| Watching | Money you expect back, who from and whether it's late. What's owed between you and each person in your household, and what happened lately. Payments worth a second look over up to a year, found the same way as [unusual activity](unusual-activity.md) notifications, whether or not those are turned on. |
| Plans | Budgets and what each covers, one-off budgets for trips and projects with what's saved up for them, bills and subscriptions, debts and their payments with a plan for paying them off, savings goals, net worth and where it could get to, what your assets cost to own, your renewals and when each is due, how this payday's money is shared out. Your balance forecast day by day and what's safe to spend until payday. |
| Days | What happened, or is due, on a day. Your calendar events. Your pay and when it's next expected. |
| Rules | What each of your rules looks for and does. |
| Drafts | A rule from what you asked for, with how many of your transactions it would change. A saved view from the filters you asked for. Each is a link for you to open, check and save, nothing is saved. |

Clients are also told today's date and the currency your amounts are in, so questions like "this week" use the right
days and money is shown in your currency.

Accounts and anything else shared with you are included, with who shares them. A shared account's bank is only named,
without when it needs renewing, and its standing orders and direct debits are only there as bills.

**Sort codes, account numbers, IBANs and standing order references are never given as fields of their own.** A card's
last digits are. Sign-in and security settings, tokens, notifications and other users aren't given at all. Descriptions,
payees and notes are sent as they are in FinTrack, whatever your bank or you put in them.

You can ask things like:

- "Have I spent money at Corner Grocer on my Example Bank accounts in the last 6 months?"
- "What was my savings balance at the end of March?"
- "What's happening next week?"
- "When would the car loan be paid off at 300 a month?"
- "Am I OK until payday?"
- "Which of my rules adds the Groceries tag?"
- "Make a rule that tags anything from Corner Grocer as Groceries."

Answers link to the FinTrack page each figure comes from, so you can check it. Links are full addresses when
`FINTRACK_PUBLIC_URL` is set on your install, and only paths without it, which a client outside FinTrack can't open.
