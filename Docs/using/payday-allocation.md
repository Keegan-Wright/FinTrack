# Payday allocation

A payday allocation shares out each payday's money. So much to the bills, so much to each budget, so much to savings.
FinTrack works out what each line needs from your budgets, goals, debts and bills. It then ticks each line off once it
sees the money move.

![Payday allocation](../images/payday-allocation-desktop.png)

## Setting it up

Open **Payday allocation** from the menu. Until you set one up, it shows a suggested start made from your budgets,
debts, goals and bills, with what's left last. Press **Use this** to start from it. You can change anything afterwards.

**Where it comes from** sets the account the money arrives in, and what's shared out:

- **My pay**, the pay FinTrack found.
- **A set amount I move in**, the same amount each payday.
- **Everything paid in on payday**, whatever arrives in the account that day.
- **Money moved in from another account**. For pay that goes through other accounts first, e.g. pay into one account,
  then on to a joint account, then to the one you budget from.

Before the money arrives, the last payday's amount is shown as expected. Once it's seen, the real amount takes its
place.

## Lines

Lines are filled from the top. When the money doesn't cover them all, the lower lines show how short they are. Move a
line with its up and down arrows.

| Line | What it asks for |
|---|---|
| Budget | Its limit, less anything carried over from last month. Turn on **Ask for the whole limit** to ignore what's carried over. |
| Savings goal | Its monthly amount, nothing once it's reached. One saving up for a [trip or project](budgets.md#saving-up-for-one) asks for what that still needs a month until it starts. |
| Debt | What your [debt payoff plan](debt-payoff-plan.md) pays it this month, its monthly payment plus any extra. |
| Bills | The bills due from the account before the next payday. |
| Yearly costs | What to put aside a month for your quarterly and yearly costs, see [Bills and yearly costs](bills-and-yearly-costs.md). |
| Somewhere else | A set amount or a percentage of what's shared out, for places FinTrack doesn't see, e.g. a pension top-up. |
| What's left | Whatever the other lines don't take. Only one line can do this. |

Any line can have a set amount instead. A percentage on a budget, goal, debt or bills line is a share of what it would
ask, e.g. your half of a household budget.

Each line's money either stays in the account, goes to another of your accounts, or goes somewhere FinTrack doesn't
see.

A **Somewhere else** line can also go **Into an asset** you can change, such as a pension. Each payday it's ticked
off, its amount is added to the asset's value, see [Assets](assets.md#linking-transactions).

To change a line for one payday only, choose **Change this payday's amount** from its menu. **Use the line's own
amount** puts it back.

The **Just me** switch doesn't change your allocation. It always counts all your budgets, goals, debts and bills, those
shared with you included.

## Ticking lines off

A line ticks itself off when FinTrack sees its money move during the pay period:

- A line going to another of your accounts, when a transfer of its amount to that account is matched.
- A line going somewhere FinTrack doesn't see, when a payment of its amount leaves the account.

Each transaction ticks off one line at most, starting from the top. Lines that stay in the account have nothing to move,
so they show their number instead of a box.

You can also tick a line off by hand. Unticking a line keeps it open, so a transfer seen later won't tick it again.

## Elsewhere in FinTrack

- **Dashboard.** A card shows this payday's lines until every one is done.
- **Budgets.** A line says how much is coming in this payday, how much the allocation gives a job, and what's left to
  assign.
- **Notifications.** When payday's money arrives and there are lines to move, you get a notification, once each payday.
  It's listed in notification settings as **Payday money arriving, with allocation lines to move**.
