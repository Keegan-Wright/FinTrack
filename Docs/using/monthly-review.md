# Monthly review

The monthly review looks back at a month. What came in and went out, what stood out, and how your budgets, goals and
debts did. **Monthly review**, under Insights, opens on the month just ended. The dashboard links to it too.

![The monthly review](../images/monthly-review-desktop.png)

A month runs from payday to payday once FinTrack has picked up your pay, the same as on the Budgets and Bills pages.
Until then it's the calendar month.

The review is worked out each time you open it, so it reflects anything changed since, such as retagging. Nothing
about it is stored.

## What's in it

- **Money in and out.** Each against the month before and the average of the three before that.
- **Worth a look.** Up to three categories spent on well above or below your average over the six months before.
  Small changes are left out: a category has to move by at least £20 and a quarter, or be new spending of £50 or more.
- **Budgets.** What each had, what was spent and what was left, and how far under or over they were together.
- **Trips and projects.** Any [one-off budgets](budgets.md#trips-and-projects) that ended in the month, and how far under
  or over each went.
- **Savings goals and debts.** What went into each goal and was paid off each debt, and any goal reached or debt
  paid off.
- **Net worth.** At the end of the month, and how it changed over it.
- **Bills.** Bills that started, changed price or ended in the month.
- **Biggest spending.** The five biggest amounts spent. Moving money between your own accounts doesn't count. When
  most of your spending is tagged, it also says how many transactions have no tag.
- **Payday allocation.** The month's payday lines, and which were followed.

**Download PDF** saves the review as a PDF.

In a household, each of you gets your own review, over what you can see. Both reviews have the
**Including household** or **Just me** switch, see [Your household](household.md#including-household-or-just-me).

## Year in review

**Year in review**, under Insights or from the monthly review, looks back at a whole year. Money in and out month by
month, the biggest categories and month, what went on subscriptions, net worth at the end of each month, the one-off
budgets that ended, what each asset cost you to own, and the goals reached and debts paid off. It opens on the year
so far.

**What you pay** says how much more your bills and a visit to your usual places cost than the year before, where
there's a year before to compare with. **See what changed** opens the [Inflation](spending-insights.md#inflation)
report for that year.

![The year in review](../images/year-in-review-desktop.png)

It covers the calendar year, or the UK tax year from 6 April. Switch between them beside the year. **Download PDF**
saves the year shown as a PDF.

## Having it sent

The reviews are sent like any other notification: in the app, by email, by webhook or as a push, wherever you have
those set up. To stop them going somewhere, turn the monthly review or year in review off for it in **Notification
settings**, under **What and where**.

- **When.** The monthly review is sent after the first sync from 7am once a month has ended, up to a week after. The
  year in review is sent on 1 January, or on 6 April for the tax year. Choose which under **Alerts**, with **Follow
  the tax year**.
- **Email.** Lists the main figures, with the review's PDF attached. Like any email, the figures pass through the
  mail servers on the way to you, so leave email off for the reviews if you'd rather they didn't.
- **Push.** A short line, e.g. "October: £214.00 under budget, net worth up £1,050.00". With amounts hidden on the
  lock screen, it says your review is ready instead.
- **Webhook.** The body's `data` holds the whole review as JSON.

## Written summary

Where FinTrack runs with AI and you've turned it on, **Write a summary** on the review asks AI for a few sentences
about the month or year. The model is only given the review's figures, never your transactions. It's written afresh
each time and isn't kept, sent or emailed. Check it against the figures, as AI can get things wrong.
