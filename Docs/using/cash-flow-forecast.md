# Cash flow forecast

The forecast answers "am I OK until payday?". It starts from today's balances and adds what's expected in, takes off
what's expected out, day by day for the next three months.

## Safe to spend

The dashboard's **Safe to spend** card shows what you can spend each day until payday on top of everything forecast,
and the lowest your balance gets before then. It turns red when that goes below zero.

Safe to spend is the lowest balance before payday, shared over the days until then. Savings accounts are left out of
it, and out of the lowest point shown with it, so money put aside doesn't make either look bigger. An account counts
as savings by the type your bank gives, or as you set it with **Savings account** on the **Accounts** page, see
[Savings accounts](spending-insights.md#savings-accounts).

Without pay to go by, it runs to the end of the month instead.

### Keep at least

To always leave some money in your spending accounts, set **Keep at least** on the Forecast page. Safe to spend takes
it off the lowest balance first, so £200 kept and a lowest point of £500 leaves £300 to share over the days. It starts
at £0.

## The Forecast page

**Forecast**, under Planning, shows the whole forecast.

![The Forecast page](../images/forecast-desktop.png)

- **At the top.** Safe to spend, the lowest point and what you keep at least, with a warning when your spending
  accounts go below zero before payday.
- **Balance ahead.** A chart of each day's closing balance for the next three months, with payday marked. **Show**
  picks your spending accounts (savings left out, as safe to spend counts), every account, or one account.
- **Day by day.** Each day with money in or out, what it is and the balance after it. It lists up to payday, **Show 3
  months** lists the rest. Budgets' spending is a little every day, so it's in the balances but not listed.

## What if

**What if**, on the Forecast page, tries changes on a copy of your forecast. Nothing real changes: your bills, pay,
goals and debts stay as they are.

Add a change with **Add a change**:

- **Cancel a bill.** It stops from today, standing orders and direct debits your bank lists included.
- **A new bill.** An amount going out weekly, monthly or however often, from its first payment.
- **Change my pay.** A different amount each payday from a day on.
- **Put more towards a savings goal** or **pay more off a debt**, an amount more each month. It comes out of your
  spending account each payday, or on the 1st without pay. Money into a goal's account that FinTrack follows stays in
  your total.
- **Take out a loan.** Choose where the money goes:
  - **Straight to the seller**, as with car finance. Your balance doesn't go up, only any deposit goes out on the day.
  - **Into your spending account**, as with a personal loan. What you borrow arrives on the day.

  Then the monthly repayment the lender quotes goes out a month later, for as many months as you say. It's listed with
  your debts, with when it's paid off and what the repayments come to over what you borrowed.
- **A one-off spend** on a day.

Each change is tried straight away. Under the changes, your figures now and with them side by side:

- safe to spend a day, and the lowest your spending accounts get before payday and in the next 3 months
- the surplus a month, what all your accounts gain on average over the forecast
- when each savings goal with a target is reached and each debt is paid off

A chart shows your spending accounts' balance with the changes, and dashed, as it is.

**Save** keeps the changes by name, e.g. "Drop two subscriptions", to open again from **Saved**. The menu beside it
renames, saves as a new one or deletes it. Saved what ifs are only yours, even with sharing on. When a bill, goal or
debt a change is for has gone, the change is crossed out and changes nothing.

## The calendar

Each day ahead on the Calendar shows its forecast balance for your spending accounts, in red when it's below zero. Pick
a day and it's said above that day's list too, which is how phones show it, as they leave amounts off the grid.

## Notified when it goes below zero

FinTrack checks the forecast after each sync. When your spending accounts are forecast to go below zero before payday,
you're notified once, with the day it happens and how low it goes. You're notified again only after a forecast that
stays above zero, then goes below again. Turn it on or off for each place under **Notifications**, **Settings**, as
"Your balance forecast to go below zero before payday".

## Budget pace

On the Budgets page, this month's budgets compare what's spent with a steady pace through the month. From the fifth day
on, a budget whose spending so far would take it over by the end of the month says what it's on pace for, e.g. **On pace
for £455.00**, in amber.

You're notified once a month for each budget that's on pace to go over, unless it's already near its limit or over,
which have notifications of their own. A [one-off budget](budgets.md#trips-and-projects) is compared with a steady pace
over its own days, and you're notified once. It's "A budget on pace to go over" under **Notifications**, **Settings**.

## What's counted

| From | When |
|---|---|
| Balances | Today's, less money still pending out. Pending money in isn't added until it settles. |
| Pay | Each payday, your latest pay into the account it arrives in. Other income isn't counted until it arrives. |
| Bills | On each due day, the expected amount, until it's paid. One more than three days late is left out, as it may have moved or stopped. |
| Standing orders and direct debits | The same, for any your bank lists that isn't a bill yet. |
| Budgets | What's left of each spread evenly over the rest of its month. An overspent budget adds nothing. |
| One-off budgets | What's left of each [trip or project](budgets.md#trips-and-projects) spread evenly over its days still to come. This is on top of your monthly budgets. |
| Payday allocation | Each line moving money to another account, or somewhere FinTrack doesn't see, on each payday. This payday's lines that haven't moved yet go today. For your household's pay, it's each transfer, and what the others pay in counts as money in. |

A bill whose last payment was a move to another of your accounts, such as paying off your card, is forecast as a move.
Your card's balance goes up by the same amount, so the total isn't cut twice.

Savings goals and debts are only counted through your payday allocation. Their payments are most often a standing
order or direct debit, which is a bill already.

Joint accounts count in full.
