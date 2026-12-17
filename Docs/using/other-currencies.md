# Money in other currencies

FinTrack works in one currency, the one for `APP_CULTURE` (pounds for `en-GB`). An account in another currency,
such as a euro or dollar account, still syncs and shows its money in its own currency, e.g. `EUR 12.50`.

FinTrack doesn't convert between currencies. So money in another currency is left out wherever amounts are added up
or compared, rather than added in at a rate that may be wrong.

## Where it's left out

- The dashboard's money in and out and its balance total.
- Reports, spending insights, budgets, the monthly and yearly review, and the tax year.
- The cash flow forecast. An account in another currency isn't followed, nor what's paid from it.
- The large payment notification, as its amount is in your currency.
- The totals in the statement PDF.

These pages say when something is left out, e.g. "Money in EUR isn't counted, as it isn't converted to GBP."

## Where it shows apart

- **Accounts.** Each currency is added up on its own, e.g. "3 accounts · £1,000.00 · EUR 40.00 in total".
- **Net worth.** Accounts in another currency are listed under "In other currencies", in their own currency. They
  aren't in your net worth.
- **Transactions.** With accounts in more than one currency, "More filters" has a Currencies filter.

## Importing

A file is imported in its account's currency. When an OFX file says it's in another currency, the import says so
before you go ahead. Its amounts are still taken in the account's currency.
