# Spending insights

More ways to look at your spending, on the **Reports** page under Insights. Each view has its own tab, next to
**Over time**, **By account** and **By tag**, and takes the same filters.

- [Trends](#trends): what's changed against your average.
- [Compare](#compare): two months side by side.
- [Needs, wants and savings](#needs-wants-and-savings): your spending against the split you aim for.
- [Places](#places): where you spend, shop by shop.
- [Inflation](#inflation): what you pay against the same dates a year earlier.
- [Calendar](#calendar): each day shaded by what you spent, with your paydays.
- [Health figures](#health-figures): four figures on the dashboard, and short pointers when one crosses a line.

Each tab has **Export PDF**, which saves what the tab shows for your filters, as the other reports do:

- **Trends.** Every category against its average, with the average you chose, then charts of the six furthest from it.
- **Compare.** The two months you chose, all your spending first.
- **Needs and wants.** The latest month against your split, then every month by group.
- **Places.** Every place, the most spent first, with its visits and what a visit costs.
- **Inflation.** The three headlines, then the bills, places and tags behind them, with the bills first paid or no
  longer paid since a year earlier.
- **Calendar.** Each month shaded as on the page, with the key, your paydays and the countdown to the next.

It can't be pressed while there's nothing to show, such as trends for dates in one month, needs and wants before
your tags are grouped, or inflation without a year of earlier history.

## Trends

**Trends** looks for what's changed. Each category's spending in the last month of your dates is set against what
you usually spend on it, the average of the months before. The ones furthest from their average come first, e.g.
"Eating out £180.00, 38% above average".

![Trends on the Reports page](../images/spending-trends-desktop.png)

Choose a category to see every month in your dates. Each bar is what you spent that month, and the dashed line its
average over the months before it, so you can see whether a jump is new or has been building.

- **Average over.** 3, 6 or 12 months, beside the title. It starts at 3, so it's useful with only a few months of
  history.
- **Your dates.** Only the months in your dates are shown and averaged. Near the start the average is over fewer
  months, and the first month has none. With no start date it begins at your first transaction. With no end date it
  stops at the month just ended, as a month still going would look low.
- **Categories** are your tags and your bank's categories. A transaction with several counts towards each.
- **Spending only.** Money back, like a refund, isn't taken off, and moving money between your own accounts is left
  out.
- **New spending**, with nothing in the months before, says so instead of a percentage.

## Compare

**Compare** puts two months of your dates side by side, category by category, with the biggest changes first. It
opens on the last month against the one before. Choose others beside the title. Changing the first month compares it
with the one before it, then choose another under **Against**, such as the same month a year before. Your dates work
as on Trends, and need to cover at least two months.

![Comparing two months](../images/spending-compare-desktop.png)

**Total** at the top is all the spending in each month, each transaction counted once whatever its categories. It
can be less than the categories added up.

On both tabs, a month runs from payday to payday once FinTrack has picked up your pay. Until then it's the calendar
month.

## Needs, wants and savings

Each of your tags can count as a need, a want or savings. **Needs and wants** then shows how your money in is shared
out between them, against the split you aim for. It starts at 50/30/20: half on needs, 30% on wants and 20% saved.

![Needs, wants and savings on the Reports page](../images/needs-and-wants-desktop.png)

### Grouping your tags

On the **Tags** page, choose a group beside each tag, or clear it for none. A tag shared with you takes the group its
owner chose, and you can change it if they let you change the tag.

![Choosing each tag's group](../images/tag-groups-desktop.png)

- **Need.** Things that have to be paid, like rent, food and bills.
- **Want.** Things you choose, like eating out or a holiday.
- **Savings.** Money put by, in a savings account, a goal or paying a debt off early.

### What it shows

- **The latest month** in the filters. Money in, then what went on needs, wants and savings, each as a share of money
  in. The mark on each bar is what you aim for. **Other spending** is everything with no tag in a group.
- **Month by month.** Each month's spending in each group, stacked.

A month runs from payday to payday once FinTrack has picked up your pay, the same as on the Budgets page. Until then
it's the calendar month.

### How it's counted

- **Each transaction counts once.** A split transaction counts each part by its own tag. Any other goes in the first
  of need, want and savings its tags are in.
- **Money back** with a tag in a group, like a refund, comes off that group, never below nothing.
- **Moving money between your own accounts** only counts towards savings, and only when its tag is in savings. Tag
  the move into your savings account, and it's counted as saved. Otherwise it's left out, as it isn't spending.
- **Money in** leaves out transfers, the same as the other reports.

### Your split

**Your split** changes what you aim for. The three have to add up to 100%.

## Places

**Places** shows where you spend. Each shop, cafe or company you paid is listed with how often you went, what you
spent there and the average payment, the most spent first. Choose one to see what you spent there each month.

![Places on the Reports page](../images/places-desktop.png)

### How places are found

A place is worked out from your bank's description of each payment. The parts that change from one payment to the
next are taken off, so each visit to the same shop groups together:

- how it was paid, e.g. "CARD PAYMENT TO" or "CONTACTLESS"
- a payment service before the shop's name, e.g. "SQ \*"
- dates and times, card numbers, store numbers and references
- the country, the currency and the phone wallet, e.g. "GB" or "APPLE PAY"

So "CARD PAYMENT TO CORNER SHOP 1234 ON 05 DEC" and "CONTACTLESS CORNER SHOP GB" are both **Corner Shop**. A name
the bank writes in capitals is shown in title case.

Places follow your dates, the same as Trends, and count spending only. Money back isn't taken off, and moving money
between your own accounts is left out.

### Renaming and merging

Press **Rename or merge** to call a place something else. Choose another place's name to merge the two into one,
e.g. when your bank names the same shop two ways. Under **What your bank calls it**, **Take out** splits a place back
out of a merge, and **Use this name** undoes a rename.

Your names are your own. Someone you share an account with names places their own way.

### Rules for a place

A rule can look at the place: choose **Place** in a rule's conditions, or press **Make a rule** on a place. The place
is as you name it, so a rule for "Weekly shop" covers every place you've merged into it. When you rename or merge a
place, your rules on places run again over your transactions, so their tags follow the new name.

## Inflation

**Inflation** shows how much more you pay for the same things than a year earlier, from your own bills, places and
tags. It isn't a price index, and nothing is looked up outside FinTrack. It's what you pay, so buying more or
switching to a dearer brand shows as a rise too.

![Inflation on the Reports page](../images/inflation-desktop.png)

There's a headline for each of bills, places and tags. They're never added together, as the same payment can count
in more than one, e.g. a bill paid to a shop with a tag on it.

### Bills

Each bill paid in both periods is compared by the price of a payment. A bill whose amount varies with use, such as
energy, is compared by its average payment and marked **varies with use**. The headline is what those bills cost a
year, so a big bill counts for more than a small one.

It goes by what you actually paid, so a small rise shows even when it's too small to raise a price change notice on
the Bills page. A payment refunded in full is left out, and a one-off odd payment, where the next goes back to the
old price, doesn't count as a new price.

Bills paid in only one period aren't in the figure. They're listed underneath instead, as **First paid since** and
**No longer paid**. Standing orders and direct debits stop when your bank says so. Subscriptions and bills
you added yourself count as stopped after two missed payments, as one could just be late.

Banks only give FinTrack a direct debit's latest payment, so older payments aren't linked to it on the Bills page.
The report finds them by the payee, the amount and the bill's schedule, without changing anything.

### Places

Each place you went to at least six times in both periods is compared by the average a visit, so going more often
isn't a rise. Buying more each time is. Payments for your bills aren't counted here, as they're already in the bills
figure.

### Tags

Each tag or bank category you spent on in both periods is compared by everything you spent on it. So spending more
often does count as a rise here. A tag you only used in one period is left out, so starting to use a new tag doesn't
look like a rise.

If you connected an account partway through the earlier period, its spending from before then is missing, so your
tags can look like they rose more than they did.

### Your dates

With no dates chosen, it compares the last 12 full months with the same months a year earlier. With less history
than that, it compares as many of the last full months as it can and says which. It needs at least 13 months of
transactions to compare anything. Until then, it says when your transactions start.

With dates chosen, it compares them with the same dates a year earlier. Dates after today are cut off at today, so a
year that's still going is compared with the same days last year.

## Calendar

**Calendar** shades each day by what you spent, darker for more, a month at a time with the newest first. It's a
quick way to see your busy days, weekends that cost more, or the days after payday.

![The calendar on the Reports page](../images/spending-calendar-desktop.png)

- **The shades.** Your days with spending are split into four equal shares, so a few big days don't make the rest
  look empty. The day you spent most on is always the darkest. Hover over a square in the key to see what each shade
  goes up to. Grey days are ones with nothing spent.
- **Paydays** have a ring round them, and the countdown to your next one is beside the title. Both show once FinTrack
  has picked up your pay, the same as on the Budgets and Bills pages.
- **A day** opens your transactions on that day.
- **Your dates.** With no start date it begins at your first transaction, and with no end date it runs to today.
- **Spending only**, as on [Trends](#trends). Money back isn't taken off, and moving money between your own accounts
  is left out.

## Health figures

The dashboard's **Health** card shows four figures for the month just ended, each with a small line of its last 12
months. Runway is as of today. When your months run from payday to payday, the card shows the month's dates, e.g.
"31 Oct – 29 Nov". The card shows once there's a finished month with transactions in it.

![The health figures on the dashboard](../images/health-tiles-desktop.png)

- **Savings rate.** What you saved, as a share of your income.
- **Runway.** How many months the money you can get at would last. That's every account except cards, savings
  included, after pending payments. It's divided by your average needs over the last 3 months. Until you've put tags
  in groups, it's divided by all your spending instead. It's how long you'd manage if your income stopped. Under it,
  how long the money would last with your household income still coming in, or that the income covers your
  spending.
- **Bills against income.** What your bills took of your income, with your bills against everything else you spent
  under it.
- **Debt to income.** What you paid towards your debts, as a share of your income.

**Your income** is the month's money in, or your household's monthly income when that's more. Pay that goes into an
account you can't see still counts that way, and pay already in your accounts isn't counted twice. With **Just me**
it's your own income. See [Your household](household.md#household-income).

They're worked out each time you open the dashboard, over the accounts in view, and nothing about them is stored.
In a household, each of you sees the figures for what you can see.

### How saving is counted

- **Moving money into a savings account** counts. Money taken back out comes off, so a month can be below nothing,
  shown as how much more was taken out than put in. Moving money between two savings accounts doesn't count.
- **Each move counts once**, by its side on the savings account, whether FinTrack, a rule or you marked it a
  transfer.
- **A savings goal that tracks tags** counts its tagged transactions, unless the money went to or from a savings
  account, as that's counted already.
- **A goal on a savings account** is counted through the account. A goal you type the amount of isn't counted, as
  typing a number doesn't move any money.
- **Money in** leaves out transfers, the same as the reports.
- **The month** is your pay period, payday to payday, once FinTrack has picked up your pay. Each payment counts in
  the one period its date falls in.

### Savings accounts

FinTrack goes by the account type your bank gives. If it's wrong, for example a pot your bank calls a current
account, turn on **Savings account** on the account's card on the **Accounts** page, or turn it off. The switch is
on your own accounts, not cards or accounts shared with you. It also changes what **Safe to spend** leaves out. The
**ISA** switch beside it is for the [tax year](tax-year.md).

![The savings account switch on an account](../images/accounts-desktop.png)

### Pointers

Under the figures, a short note shows when something crosses one of these lines. They say what's so, never what to
do.

- **Runway under 3 months.**
- **Saving under 10% of income.** Or, when it's above that, **saving less than usual 3 months running**, below its
  average over the 6 months before each.
- **Debt payments over 36% of income.**
- **Bills over 50% of income.** In a month with no money in, **bills over 60% of spending** instead.
- **A category above its average 3 months running**, at least £20 and a quarter above the average of the 6 months
  before each. Up to three, the furthest above first.

