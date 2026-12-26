# Looking ahead

Where your net worth could get to by an age you choose, if you keep saving as you do now and what you own grows as
you expect. Open **Net worth**, under **Insights**, and choose the **Looking ahead** tab.

![Looking ahead, with the figure at 67, the chart by age and what if](../images/looking-ahead-desktop.png)

- [Setting it up](#setting-it-up)
- [What it shows](#what-it-shows)
- [A goal and withdrawals](#a-goal-and-withdrawals)
- [What if](#what-if)
- [How it works it out](#how-it-works-it-out)
- [A PDF](#a-pdf)

## Setting it up

The first time, press **Set it up** and give:

- **Month you were born.** Your age comes from it. Only the month is kept.
- **Up to the age of.** 67 to start with, anything from 18 to 100, for example when you'd like to stop work.

Everything else starts with a sensible guess. To change it later, press **What it assumes**:

- **Saved in cash a month.** Leave it blank and FinTrack works it out from your last 12 full months, see
  [Saving](#saving). Type a figure to use that instead.
- **Save a debt's payments once it's paid off.** On, to start with. When a debt is paid off, what you paid on it each
  month is saved from then on. Turn it off if you expect to spend it.
- **Raise payments into assets with inflation.** On, to start with. It's for the **Added each month** on your
  [assets](assets.md#adding-an-asset), like a pension paid into from your pay. Turn it off if you pay the same amount
  every year, which buys less as prices rise.
- **Inflation a year.** 2% to start with.
- **Growth.** A yearly rate each for property, pensions, investments, vehicles, cash and accounts, and other assets.
  Blank means it follows inflation, so it keeps its value in today's money. A vehicle that loses value takes a rate
  below 0.
- **Ups and downs.** How many points each kind's growth is out by in a typical year. They start as rough figures to
  begin from: investments 15, pensions 10, property 8, vehicles and other assets 5, cash 1. 0 is steady growth. Blank goes back to the rough figure.

## What it shows

Every figure is in today's money, so £100,000 at 67 buys what £100,000 buys now.

- **At 67**, or the age you chose. Your net worth then, with a range under it that 8 in 10 simulated runs end up
  in, see [The range](#the-range).
- **Without your home.** The same, leaving out every property and the mortgages on them, so you can see what you'd
  have to live on. Only shown when you have a property on [Assets](assets.md).
- **Saved in cash a month**, where that figure comes from, and what goes into your assets on top of it.
- **Your goal**, if you have one, and roughly how likely it is.
- **Over time.** A chart by age. The line is your net worth, the shaded band the range, the dashed line without your
  home.
- **How it gets there.** What takes you from today's net worth to that figure, each part in today's money. What's
  paid into your assets, what you save, growth above inflation, debts going down, their payments saved afterwards and
  what you withdraw. It adds up to the line, not the band.
- **Debts paid off.** Each debt paid off before that age, with the month and your age then.

The **Just me** switch at the top works here too, see [Your household](household.md).

![Looking ahead on a phone](../images/looking-ahead-phone.png)

## A goal and withdrawals

Under **Goal and withdrawals**, press **Change your plans**.

- **A goal** is a net worth you'd like to have by an age, in today's money, with or without your home. FinTrack says how
  many simulated runs in 10 reach it, for example **About 7 in 10**. It never says it's certain.
- **Withdrawals** are one-off amounts, up to 10. Give each a name, an amount in today's money, the age you take it and
  what it's taken from. It's spent, like a house deposit, unless you turn on **Keep it as cash**, for tax-free cash from
  a pension or money from selling a property. If there isn't enough of what it's taken from, cash covers the rest,
  which can take your cash below 0.

They happen in the month you reach the age. Anything at an age you've already reached, or after the age you're looking
ahead to, is left out.

## What if

Try a change without saving it. Under **What if**, give **More saved a month**, below 0 for less, or **Years later**,
below 0 for earlier, and press **Try it**. Everything above shows the change, and says what it's showing. Press
**Back to as it is** to go back. Saving what it assumes clears the what if.

## How it works it out

It starts from today's net worth, the same as the **Over time** tab, and goes forward a month at a time.

- **Accounts and cards** are cash, growing at the cash rate. An account linked to a loan on **Debts** counts as that
  loan instead. Accounts in another currency are left out, as net worth leaves them out.
- **Assets** grow at the rate for their kind. A pension paid into from your pay grows by its **Added each month**
  too, see [Assets](assets.md#adding-an-asset). That amount rises with inflation, unless you've
  turned that off.
- **Debts** are paid at their monthly payment, with their interest, until they're paid off. Payments stay as they
  are, so a debt costs a little less each year in today's money. A debt whose interest is more than its payment
  keeps growing.

### The range

The line is your net worth if everything grows at the rates you gave, every year. Real years aren't like that, so
FinTrack also runs it 2,000 times, each with its own good and bad months, sized by the ups and downs you gave. The
shaded band leaves out the best 1 in 10 and the worst 1 in 10.

- Your rates stay the middle, so half the runs do better and half worse. Larger ups and downs widen the band.
- Pensions and investments rise and fall together, as they're mostly in the same markets. Everything else goes its own
  way.
- The runs use the same luck each time, so the figures only change when something of yours does.
- Saving, inflation and debts go the same way in every run.

### Saving

Saved in cash a month goes into cash each month and rises with inflation. Worked out, it's your money in less your money out
over your last 12 full months, fewer if you've less history. Transfers between your accounts are left out, and money
paid into an asset is added back, as it isn't spent. Debt payments stay out, as the debts going down already count
them.

It's an estimate, not a prediction. It leaves out tax and pension rules, and markets can do worse
than any of the runs.

## A PDF

Press **Export PDF** for a PDF of the tab you're on.

- **Looking ahead.** The figures, every 5 years to the age you chose, your goal and withdrawals, what it assumes
  and the debts paid off. A what if you're trying goes into the PDF too.
- **Over time.** Today's net worth and how it's changed, its value at the end of each month over the range you chose,
  and what makes it up.
