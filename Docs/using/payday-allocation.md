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
- **My household's pay**, when you and the people you live with pay into one shared account. See
  [Sharing out your household's pay](#sharing-out-your-households-pay).

Before the money arrives, the last payday's amount is shown as expected. Once it's seen, the real amount takes its
place.

If you're paid more than a week early, e.g. before Christmas, FinTrack picks that pay up on the day it was due. The
payday keeps its usual date, and money you've moved since the pay arrived counts towards it.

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

## Sharing out your household's pay

Use this when everyone's pay goes into one shared account and the household's costs are paid from there. FinTrack works
out what each person pays in, and every transfer to make after that.

![A household's payday](../images/household-payday-desktop.png)

Add the people you live with on the [Household](household.md) page first. Then, in **Where it comes from**, choose the
shared account and **My household's pay**.

**How you share** has three choices:

- **Each person keeps an amount and pays in the rest.** For example, you each keep enough for the bills in your own
  account.
- **By what each person is paid.** Whoever is paid more pays in more.
- **Evenly.** Everyone pays in the same. If that's more than someone is paid, the others cover the rest.

With the last two, you only pay in enough to cover your lines. Each person keeps whatever remains of their pay, so a
**What's left** line gets nothing.

For each person who pays in, choose the account they're paid into. If it isn't one of the accounts you can see, choose
**An account FinTrack doesn't see**. Their pay is the monthly income shown on the Household page. When that follows
their pay, it shows as expected until this payday's arrives.

If you haven't set up an allocation yet, your household budgets are added as lines to start you off.

### Moving the rest on to another account

Use **Move the rest on to** if one shared account pays the bills and you budget from another, e.g. with a different
bank. Everyone still pays into the shared account. It keeps enough for the bills paid from it, and everything else
moves on in one transfer. Your other lines are then paid from the second account, and what isn't assigned stays there.

The shared account only keeps money for its bills when you have a **Bills** line. To keep more there, point a line at
it.

### Who pays in

This shows what each person is paid, keeps and pays in. It also shows the bills due from their own account, and warns
you when those come to more than they keep. Press the number of bills to see each one and when it's due.

Those bills are left out of the **Bills** line. It asks for the bills due from every other account, and sends the money
to the account each one is paid from.

### Where it needs to go

Every transfer to make this payday, in order:

1. What each person pays into the shared account.
2. What moves on to your second account, if you've chosen one.
3. What goes on to other accounts, grouped by bank. Lines going to the same account are added up into one transfer.
4. What's paid somewhere FinTrack doesn't see.

What isn't sent on stays in the shared account, or in the second account if you've chosen one.

You tick off transfers here, not lines. A transfer ticks itself off once FinTrack has seen all of it move, even in
several payments. Until then it shows how much has moved so far. You can also tick it off by hand.

### Letting the others see it

Turn on **Let the people who pay in see this** in **Where it comes from**. Anyone who pays in, and who you're
[linked with](household.md), then sees the payday on their own **Payday allocation** page. They see what each person is
paid and pays in, every line, and where the money goes. They can't change it or tick anything off.

They see it as it was when you last opened it or FinTrack last synced your accounts. It's off to begin with. They stop
seeing it when you turn it off, take them out or end the link.

## Elsewhere in FinTrack

- **Dashboard.** A card shows this payday's lines, or your household's transfers, until every one is done.
- **Budgets.** A line says how much is coming in this payday, how much the allocation gives a job, and what's left to
  assign.
- **Notifications.** When payday's money arrives and there are lines to move, you get a notification, once each payday.
  It's listed in notification settings as **Payday money arriving, with allocation lines to move**.
