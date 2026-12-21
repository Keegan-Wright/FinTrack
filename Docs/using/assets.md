# Assets

Your home, a pension or investments are often most of what you're worth, but a bank sync never sees them. Add them on
**Assets**, under **Money**, and FinTrack counts them in your net worth at the values you give them. It can also show
what each costs you to own, such as a car's fuel, insurance and repairs.

- [Adding an asset](#adding-an-asset)
- [Updating its value](#updating-its-value)
- [Linking transactions](#linking-transactions)
- [Running costs](#running-costs)
- [Reminders](#reminders)
- [Changing or deleting one](#changing-or-deleting-one)
- [Sharing an asset](#sharing-an-asset)
- [A mortgage on it](#a-mortgage-on-it)
- [Renewals](#renewals)

## Adding an asset

On **Assets**, press **Add an asset** and fill in:

- **Name.** For example Home or Workplace pension.
- **What it is.** Property, pension, investments, vehicle, cash or other.
- **Value** and **On.** Your best estimate and the day it was worth that, today to start with. Your net worth counts
  it from that day.
- **It's an ISA.** For cash or investments only. Money paid into it counts against your ISA allowance on
  [Tax year](tax-year.md). Use it for an ISA your bank can't connect, such as a stocks and shares ISA.
- **Owned since.** Optional, the day you got it. Its [running costs](#running-costs) since you got it count from this
  day, or from the day you added it without one.
- **Added each month.** Optional, money paid in without going through your bank, such as pension contributions from
  your pay, your employer's part too. [Looking ahead](looking-ahead.md) grows the asset by it each month.
- **Remind me to update its value.** On, every 3 months, to start with. See [Reminders](#reminders).

Nothing is looked up for you. You type each value in, from a statement, a valuation or your own estimate.

## Updating its value

Choose **Update value** from an asset's menu, or on its own page. Each value holds from its day until the next, so
your net worth uses the latest value by each day. A past day goes into its history at that day. Giving a day that
already has a value replaces it. A value can't be for a day after today.

Press an asset's name to see its own page, with its value over time, every value it's been given, latest first, and
the transactions linked to it. To take a value out, for example one typed in by mistake, press the bin beside it.
The value before it then holds until the next. An asset keeps at least one value.

## Linking transactions

Money you pay into an asset from your bank, such as a one-off into your pension, can be linked to it so its value
goes up without waiting for the next statement. Money out of it, such as a pension withdrawal, takes value off.

- **One transaction.** Open it on **Transactions** and choose **Pays into an asset**, or **Taken out of an asset** for
  money in. Leave it on **Paid in**, or **Taken out**, and choose the asset. Choose **No asset** to take the link off.
- **Many at once.** Select them and choose **Into or out of an asset**, leaving it on **Value**, see
  [Changing many transactions](changing-many-transactions.md).
- **As they arrive.** Make a rule with **Pay into asset**, see [Rules](rules.md).
- **From your payday.** A **Somewhere else** line on your [payday allocation](payday-allocation.md) can go
  **Into an asset**, for money going somewhere FinTrack has no account for, such as a pension top-up. Each payday the
  line is ticked off, by you or by FinTrack seeing the money leave, its amount is added to the asset.

A linked transaction counts from the day after the latest value until you give the asset a new value. The new value
replaces them, as it should already include what you paid in. Payments from before the latest value are listed but
don't count. The asset's value then says **with payments since**.

A payday line counts the same way, from the day it was ticked off. If a transaction ticked the line and that
transaction is linked to the asset too, it's counted once.

You can link a transaction or a payday line to an asset you can change, yours or one shared with you. Payments into
a shared asset count for everyone who sees it, but each of you only sees the transactions on accounts you can see,
and only your own payday lines.

A linked transaction still counts as spending in your reports. If the money moved between your own accounts, mark
it as a transfer too.

## Running costs

What an asset costs you to own, such as a car's fuel, insurance and repairs, or a home's maintenance. These don't
change its value. A transaction counts as one of two things, a change to the asset's value or a running cost of it,
never both.

- **One transaction.** Choose **Pays into an asset**, switch to **Running cost** and choose the asset.
- **Many at once.** Choose **Into or out of an asset** and switch to **Running cost**.
- **As they arrive.** Make a rule with **Running cost of asset**, see [Rules](rules.md).
- **A bill.** In a bill's dialog, choose the asset under **Running cost of**, for example your car insurance. Its
  payments count as the asset's costs, unless you've linked a payment to an asset yourself. Its line on **Bills**
  then says so, for example "Running cost of Car".

The asset's page shows its **Running costs**:

- **Last 12 months.** What it cost over the last 12 full months, the current month left out, and what that is a
  month.
- **Since you got it.** What it's cost from its **Owned since** day, or from the day you added it, to today.
- **Value up** or **Value down.** How its value changed over the same 12 months, beside the costs but not part of
  them. It's left out when the asset had no value at the start.
- **Each month.** What it cost by tag, for example "Fuel £60.00 · Insurance £35.00". A payment counts under your
  tags, the bank's category without any, or **Untagged**. A payment with two tags counts under both, but once in the
  month's total. A split counts only its parts with that tag.
- **Payments.** The latest 10, with the bill each pays or who linked it. **Show all** lists the rest.

Money back, such as a refund, takes off the costs. Running costs count everyone's payments, for an asset shared with
you, but you only see those on accounts you can see.

A home's mortgage payments aren't counted, as they pay off the debt rather than cost you to own it. Its page says
so.

[Year in review](monthly-review.md#year-in-review) lists what each asset cost you to own that year.

![A car's running costs](../images/asset-running-costs-desktop.png)

## Reminders

Unless you turn it off, you're notified once an asset has gone the months you chose without a new value, for example
"Home is due a new value". Choose from 1 to 24 months. The asset also says **Due a new value** on **Assets**.
It can be turned off for each channel under **Settings**, **Notifications**, as **An asset due a new value**.

You're reminded once for each value. Giving it a new value starts the wait again. Reminders are checked after each
sync, so they need a connected bank.

## Changing or deleting one

**Edit** changes its name, what it is, the day you got it and its reminder. Its value is changed with
**Update value**, so its history is kept.

**Delete** takes it and its history away, and your net worth no longer counts it on any day. Its transactions are
no longer linked to anything, it's taken out of your rules, bills are no longer a running cost of it, and payday
lines into it still go somewhere else but no longer into an asset. If you sold it, give it
a value of 0 instead to keep its history.

Your own assets are in your [backup](your-data.md#backup), but not those someone shares with you.

## Sharing an asset

A home you own with someone can be shared with them. Under **Settings**, **Sharing**, open the person and tick the
asset on the **Assets** tab:

- **See** lets them see it and its values. It counts in their net worth too, unless they choose **Just me**.
- **Change** also lets them edit it and give it new values. They're reminded when it's due one, and you see what
  they changed under **Recent activity**.

Only you can delete it. Their net worth names it with whose it is, for example "Home · Sam Smith's".

## A mortgage on it

A mortgage on **Debts** can say which property it's on, to see how much it owes against the home's value. See
[Mortgages](mortgages.md).

The property's page then shows its **Equity**: its value less what the mortgages on it owe, for example "After
£180,000.00 owed on Mortgage", with a link to each. Only mortgages you can see count. Below 0 is negative equity, and
shows as a warning.

## Renewals

An asset's own page lists its [renewals](renewals.md), such as a car's insurance, MOT and service, soonest first. Press
**Add a renewal** there to add one already linked to it.
