# Unusual activity

FinTrack checks what each sync brings in for payments worth a second look, and sends a notification for each. Every
one can be turned on or off for each channel, as every notification can, under **Settings**, **Notifications**.

- [What's checked](#whats-checked)
- [When it's fine](#when-its-fine)

## What's checked

Only booked money out is checked. Pending payments wait until they book, and moving money between your own accounts
is left out.

| Notification | When |
|---|---|
| A payment that may have been charged twice | Two payments with the same amount and description on the same account, within 2 days of each other. |
| Your bank charging a fee or interest | Your bank marks it as a fee or interest, or its description says so, e.g. "Unarranged overdraft fee". Fees for paying in another currency aren't checked, as banks show them in too many ways. |
| A large payment somewhere you have not paid before | A payment of at least your **Payments of** amount under Notifications, at a place you've never paid before. Places go by your names for them, as on the [Places](spending-insights.md#places) report, so a place you renamed or merged counts as one. It's said in place of the large payment notification. If you turn it off, you still hear about it as a large payment. |
| A bill you ended charging again | A payment to a bill you ended, after the day you ended it, from the bill's account and close to what it cost. A bill that ended because your bank cancelled its standing order or direct debit isn't checked. |

Each one opens your transactions on the day, searching for the payment.

[AI chat and AI clients](ai-clients.md#what-it-can-read) can run the same checks over any days up to a year, e.g. "has
my bank charged me anything this year?". They don't find large payments somewhere new, as that depends on your alerts.

## When it's fine

Two coffees at the same price on the same morning are both real. When a notification is nothing to worry about, mark
it read. It's sent once for each payment, or each pair, so it won't come back.
