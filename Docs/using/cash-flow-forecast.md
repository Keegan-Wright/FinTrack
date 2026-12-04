# Cash flow forecast

The forecast answers "am I OK until payday?". It starts from today's balances and adds what's expected in, takes off
what's expected out, day by day for the next three months.

## Safe to spend

The dashboard's **Safe to spend** card shows what you can spend each day until payday on top of everything forecast,
and the lowest your balance gets before then. It turns red when that goes below zero.

Safe to spend is the lowest balance before payday, shared over the days until then. Savings accounts are left out of
it, and out of the lowest point shown with it, so money put aside doesn't make either look bigger.

Without pay to go by, it runs to the end of the month instead.

## What's counted

| From | When |
|---|---|
| Balances | Today's, less money still pending out. Pending money in isn't added until it settles. |
| Pay | Each payday, your latest pay into the account it arrives in. Other income isn't counted until it arrives. |
| Bills | On each due day, the expected amount, until it's paid. One more than three days late is left out, as it may have moved or stopped. |
| Standing orders and direct debits | The same, for any your bank lists that isn't a bill yet. |
| Budgets | What's left of each spread evenly over the rest of its month. An overspent budget adds nothing. |
| Payday allocation | Each line moving money to another account, or somewhere FinTrack doesn't see, on each payday. This payday's lines that haven't moved yet go today. |

A bill whose last payment was a move to another of your accounts, such as paying off your card, is forecast as a move.
Your card's balance goes up by the same amount, so the total isn't cut twice.

Savings goals and debts are only counted through your payday allocation. Their payments are most often a standing
order or direct debit, which is a bill already.

Joint accounts count in full.
