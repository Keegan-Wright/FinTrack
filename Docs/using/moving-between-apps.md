# Moving between apps

You can bring everything over from another money app, or take everything with you to one. Both are on **Your data**,
and work with [Actual Budget](https://actualbudget.org), [Firefly III](https://www.firefly-iii.org) and
[YNAB](https://www.ynab.com).

To bring in one account's history from a bank's file, see [Importing transactions](importing.md) instead.

## Moving to FinTrack

Connect your bank first, as transactions go into your connected accounts and cards. Without one, only budgets and
rules can come over.

### Getting the export

- **Actual Budget.** Open **Settings** and press **Export data**. Use the zip as it is.
- **YNAB.** Open the menu under your plan's name and choose **Export plan**. Use the zip as it is.
- **Firefly III.** **Export data** gives you the transactions. For your budgets and rules too, run its export command
  where it's installed, then choose the files it makes together:

  ```
  php artisan firefly-iii:export-data --export-transactions --export-budgets --export-rules
  ```

### Bringing it over

Under **Move from another app**, press **Choose the export**. It can be up to 10 MB. You see what comes over before
anything's saved.

![A YNAB export seen before it's brought over](../images/moving-between-apps-desktop.png)

- **Accounts.** Each of the other app's accounts is matched to yours by name. Change any that are wrong, or leave one
  out.
- **Transactions.** Ones your bank already sent aren't added again. They get the export's tags and notes where they
  have none, and keep what you've set. As with [importing a file](importing.md#importing), ones that are only
  possibly here are left out unless you turn on their switch.
- **Categories.** Each becomes a tag, along with the other app's own tags. A tag you already have under the same name
  is used.
- **Budgets.** Each becomes a monthly budget, starting this month.
- **Rules.** Each goes after the ones you already have. A rule that comes over without part of what it did says so.
  Your rules, these included, then run on the transactions that were added.

What can't come over is listed with the reason. Turn off the budgets' or rules' switch to leave them all behind.

Press **Bring it over** to save it. The transactions that were added are listed under **Your imports**, where **Undo**
deletes them. Undoing doesn't take back the tags given to transactions you already had, or the budgets and rules.

### What each app's export has

| | Transactions and categories | Budgets | Rules |
|---|---|---|---|
| Actual Budget | Yes | Yes | Yes |
| Firefly III | Yes | With the export command | With the export command |
| YNAB | Yes | Yes | YNAB has none |

Starting balances and balance corrections are left out, as they aren't money in or out.

## Moving to another app

Under **Move to another app**, choose the app. You see how much goes, what can't go and why, and how to use the file
once you have it. Then press download.

![What goes to Actual Budget](../images/moving-to-another-app-desktop.png)

**The file isn't encrypted**, as the other app has to read it. Delete it once you've moved.

It's for moving, not for keeping. For a copy of everything FinTrack holds, make a [backup](your-data.md#backup).

### Actual Budget

Everything goes in as a new budget: accounts, transactions, tags as categories, monthly budgets and rules. In Actual,
close the budget you have open, then choose **Import file**, **Actual**, and pick the zip.

A rule that matches an amount in or out, or any one of several things, can become more than one rule there.

### Firefly III

Its [Data Importer](https://docs.firefly-iii.org) only takes transactions, so some of it is by hand.

1. Unzip the file.
2. Add the accounts in `accounts.csv` and the budgets in `budgets.csv` to Firefly III.
3. In the Data Importer, import `transactions.csv` with `configuration.json`. The transactions come with their
   categories, budgets, tags and notes.
4. Add the rules in `rules.csv` by hand.

### YNAB

YNAB's [file import](https://support.ynab.com/en_us/file-based-import-a-guide-Bkj4Sszyo) takes no categories, budgets
or rules. Your tags go in each transaction's memo, so you can still see them.

1. Unzip the file.
2. Add each account to YNAB as an unlinked one, with a balance of 0.
3. In each account, choose **File import** and pick the CSV with its name.
4. Set up the budgets in `budgets.csv` by hand. `rules.csv` lists your rules for reference, as YNAB has none.
