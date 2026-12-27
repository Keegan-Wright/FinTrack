# Your data

**Your data** gives you a copy of everything FinTrack holds for you, to keep or to take to another tool. It's also
where you make an [emergency pack](#if-something-happens-to-you) for whoever would sort out your affairs, and
[import transactions](importing.md) from a file or [move to or from another app](moving-between-apps.md).

## Statement

A PDF of one pay period across all your accounts. It has money in and out, spending by tag, your bills, budgets,
one-off budgets with days in the period, savings goals and debts, then every transaction in the period.

Pick the period and press **Download statement**. Periods run from your pay day to the day before the next. Until
FinTrack picks up your pay, they're calendar months.

## Backup

A zip with a file for each kind of data:

- your accounts, and their balance and net worth history
- every transaction, with its tags, splits, transfers, the bills, debts and goals it goes towards, and the import it
  came in with
- the files you imported, in `imports.json`
- your bills, budgets and money moved between them, debts and savings goals
- your assets, with every value you gave them and, for an ISA, what you paid in from elsewhere each tax year
- your renewals, with when each was due and renewed before
- the current tax year, with your ISA allowance and Personal Savings Allowance
- your rules, tags and their groups, your needs, wants and savings split, places you renamed, money you expect
  back, calendar events and saved views
- your household and your pay
- the people to contact and what you wrote for your [emergency pack](#if-something-happens-to-you), in
  `emergency-pack.json`
- your AI chats and choices, in the [AI](../self-hosting/ai.md) image

Each file is JSON, in the same shape the [API](api-tokens.md) returns. Your transactions are also in
`transactions.csv`, to open in a spreadsheet, and `manifest.json` says when the backup was made and how many of each
it holds. Your bank connections' access and your sign in password are never in it.

Press **Download backup**. Only you can make a backup of your data, signed in on the site. API tokens can't.

### Documents

The photos and PDFs kept with your transactions and renewals are left out unless you turn on **Include documents**. They can make
the backup much bigger. See [Documents](documents.md).

With it on, the backup also has
- `documents.json`, listing each document with the transaction or renewal it's kept with, what kind it is, its file
  name and where its file is in the zip
- a `documents` folder with each file exactly as it was added, under its own name, for example `documents/till.jpg`.
  When two have the same name, the later ones are numbered, for example `documents/till (2).jpg`

With a password, the files are encrypted like the rest, though their names can still be seen. Documents on accounts someone shares with you are in it when their transactions are, that is unless you
chose **Just me**.

### Protecting it with a password

A plain backup is your financial data in plain text. Anyone who finds the file can read it. To stop that, turn on
**Protect with a password** before downloading.

![The backup on Your data, protected with a password](../images/your-data-desktop.png)

- The password needs at least 16 characters. A few words together is long enough and easy to remember.
- Type it twice, then press **Download backup**. It's used once to encrypt the zip, then forgotten. FinTrack never
  stores it.
- **It can't be recovered.** If you lose it, nobody can open the backup, FinTrack included. Keep it in a password
  manager.

Every file in the zip is encrypted with AES-256, and needs the password to open. The names of the files can still be
seen, as zips don't hide them, but not what's in them.

Why 16 characters, when your sign in password needs 15? A protected zip turns its password into a key quickly, which
is how the zip format works so other tools can open it. That makes guessing passwords against a copied file cheaper
than against FinTrack itself, so a longer password matters more here.

## If something happens to you

If you were ill or died, someone would need to know where your money is: which banks, pensions, policies and bills.
FinTrack already knows most of it. The emergency pack puts it in one PDF for a partner or executor.

![The emergency pack on Your data, with two people to contact](../images/emergency-pack-desktop.png)

### What's in it

- **People to contact.** Add your solicitor, executor, employer or anyone else with **Add someone**. Each has a name,
  and can have who they are, a phone number and an email address. Change or delete one from its ⋮ menu. Up to 20.
- **Anything else to know.** One free text box, for example where your will is kept or who looks after the pets.
  Press **Save** when you've written it.
- **Accounts.** Each bank account and card, with its bank and the last 4 digits of its number.
- **Assets.** Each asset and what it is, for example a pension, and whether it's an ISA.
- **Renewals.** Each [renewal](renewals.md), with who it's with, its reference, its notes and when it's due.
- **Debts.** Each debt and who it's owed to.
- **Bills.** Each bill, who's paid and how much how often, so it can be spotted on a statement and cancelled.

It covers your own things and anything joint or shared with you. Each line says whose it is: **Yours**, **Joint**, or
the name of whoever shared it. Everyone makes their own pack.

It never holds a password or a full account number, and leaves out balances and values, as they change. Whoever
reads it can ask each bank or provider.

The people to contact and what you wrote are encrypted like the rest of your data, and only you see them. They're in
your [backup](#backup) too.

### Making it

Press **Download pack**. You get a zip, `fintrack-pack-` and the date, with the PDF inside.

**Protect with a password** is on to start with. The password works as the backup's does, at least 16 characters,
and the PDF is encrypted with AES-256. Give the password to whoever needs it separately from the file, for example
in your will. It can't be recovered. Without a password, anyone who finds the file can read where all your money is.

Only you can make your pack, signed in on the site. API tokens and AI can't, and it's never sent by email or
anywhere else.

### Keeping it up to date

Accounts, policies and bills change, so the pack goes out of date. Six months after you last made one, you get a
**Time to update your emergency pack** notification, if you have it turned on. It doesn't say what's in the pack.
Make a new one and the next reminder is six months on. Until you've made your first, there's no reminder.

The section says when you last made it and when you'll next be reminded.

## Transactions as a spreadsheet

For just some of your transactions, filter the **Transactions** page to what you want and press **Export CSV**. The
page opens on the last 30 days, so for all of them choose **Any time** under the dates and press **Apply** first.
