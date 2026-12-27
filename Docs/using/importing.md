# Importing transactions

Your bank only sends FinTrack so much history. To bring in older transactions, or ones from another app, import a
file of them on **Your data**.

Leaving Actual Budget, Firefly III or YNAB? [Moving between apps](moving-between-apps.md) brings every account over at
once, with its categories, budgets and rules.

## Getting a file

FinTrack reads CSV, OFX and QIF files, up to 10 MB.

- Most banks have a "download transactions" or "export" page. Microsoft Money exports are OFX, Quicken ones QIF or QFX.
- Other money apps usually export CSV.

Each file goes into one of your own connected accounts or cards, so download one file per account. Accounts someone
shares with you can't be imported into.

## Importing

Pick the account under **Import transactions** and press **Choose a file**. Nothing is imported until you've seen
what the file holds.

![A CSV file read before it's imported](../images/import-desktop.png)

The dialog shows how many transactions the file holds and the days they cover, then which are already in FinTrack.

- **Already here.** The same amount within 3 days of one FinTrack has, under a similar name.
- **Possibly here.** The same amount within 3 days, under a different name. These are left out unless you turn on
  the switch to import them too.
- **Imported before.** The same row came in with an earlier import.

Only the new ones are imported, so it's safe to import a file that overlaps what the bank sent, or an earlier file.

Rows that can't be read are listed with the reason, such as a day that can't be read. In a CSV with a status column,
rows still pending or that didn't go through are left out too.

Press **Import** with the number of transactions, and they come in like the bank's. Your rules run on them,
transfers between your accounts are matched, and bills, pay and your balance history are worked out again.

### CSV columns

A CSV file can be laid out any way, so FinTrack guesses which column is which from their names and what's in them.
The first rows are shown under the columns, each headed with what it's used for. If a guess is wrong, change it.

- **Day**, **Description** and either **Amount**, or **Money in** and **Money out** apart.
- **Reference**, the bank's own id for each transaction, if the file has one.
- **Status**, for files that list pending or declined transactions.
- **Days are written like**, for when a day such as 03/04/2026 could be either way round.
- **Money out is written as positive**, for files where spending isn't negative.

The next CSV or QIF file you import into the same account is read the same way, unless guessing reads more of it.

### The wrong way round

Card exports often show spending as positive. When the amounts look the wrong way round against what's already in
the account, or a card's file is mostly money in, FinTrack says so. This is for QIF files and CSV files with one
amount column. Press **Turn them round** to flip them.

## Undoing an import

Each import is listed under **Your imports** with its file, account, number of transactions and days. Press **Undo** to
delete all of its transactions.

Notes, tags, splits and documents you've added to them go too. FinTrack tells you how many have any before you
confirm.

## Things to know

- Import only the days before your bank's history starts, or days it has already sent. A day imported before the bank
  sends it would then be there twice, as the bank's transaction looks new to FinTrack.
- A file is taken in its account's currency. An OFX file in another currency is flagged before you import it, see
  [Money in other currencies](other-currencies.md).
- Imported transactions say which file they came from. It's in your [backup](your-data.md), the CSV exports and the
  AI tools.
