# Using your data from scripts and other apps

An API token lets scripts or other applications read your FinTrack data without signing in. It's for showing a balance
on a dashboard, or this month's spending in a notification.

A token **only reads**, unless you let it [make small changes](#making-changes) when you make it. It can't see your
profile, your settings, or anything you can't see yourself. Treat it like a password: anyone who has it can read your
accounts.

## Making a token

1. Open **API tokens** from the menu.
2. Press **New token**.
3. Give it a name you'll recognise, such as **Spending script**, and choose when it expires: in 30 days, 90 days, a
   year, or never.
4. Leave **Let it make small changes** off if it only needs to read.
5. Confirm it's you:
   - If you sign in with a password, enter it.
   - If you sign in through single sign-on, you're sent to sign in there again first, then come back to finish.
6. Copy the token. **You won't see it again**, so put it straight where it's needed, or in a password manager.

![API tokens](../images/api-tokens-desktop.png)

You're emailed whenever a token is made or revoked, so one you didn't make doesn't go unnoticed.

## Using a token

Send it in the `Authorization` header as a bearer token:

```sh
curl -H "Authorization: Bearer ftk_..." https://fintrack.example.com/api/budgets
```

Any token can read these parts of the API:

- Accounts and their balances, `api/accounts`
- Transactions, searching them all at once or a page at a time, `api/transactions`
- Budgets, bills, debts, savings goals, assets, renewals, calendar events and saved views
- Tags, pay periods, net worth, the dashboard's figures, the health figures, `api/health`, places, `api/places`,
  the tax year, `api/tax-year`, and the reports

Anything else answers **403**, other than the changes below for a token that can make them. Where FinTrack runs with AI, a token can instead be made for AI clients, which only
works through MCP, see [Using FinTrack from AI clients](ai-clients.md). Those tokens are refused by the API, and API
tokens are refused by MCP. A token that's wrong, expired or revoked, or whose account is locked, answers **401**.

To see every endpoint, open `/openapi/v1.json` in your browser while signed in. The endpoints a token works on
list the `ApiToken` scheme, with `write` on those that need one that can make changes. The document is in the OpenAPI 3.2 spec.

## Making changes

A token made with **Let it make small changes** on can also do these, and nothing else. It's marked **Can make
changes** on the API tokens page.

| What | Request | Body |
|---|---|---|
| Add tags to a transaction | `POST api/classifications/transactions` | `{"transactionId": "...", "classifications": [{"classificationId": "..."}]}` |
| Write a note on a transaction | `PUT api/transactions/{id}/note` | `{"note": "..."}` |
| Mark a bill paid | `PUT api/bills/payments/{transactionId}` | `{"billId": "..."}` |
| Start a sync | `POST api/sync` | None |

- **Tags** are ones you already have, from `GET api/classifications`. A token can't make, rename, delete or take off
  tags.
- **A note** replaces the one that's there. A blank one clears it.
- **A bill** is paid by saying which transaction paid it. A `billId` of `null` says it pays no bill.
- **A sync** fetches your own accounts, the same as syncing from the menu. Banks limit how often they're asked, so
  don't start one on a short timer.

If someone shares an account with you and lets you change it, the token can tag and note its transactions too.

You can't change what a token may do once it's made. Make a new one and revoke the old one. AI clients only ever read.

## Expiry and revoking

A week before a token expires, and again once it has, you get a notification saying so. Make a new one and swap it in
before the old one stops.

**Revoke** on the API tokens page stops a token straight away. Revoke any token that might have leaked, and any you no
longer use. Tokens that never expire are marked, so they stand out.

Your admin can also revoke all your tokens, for example if one has leaked. You're emailed if they do.

## Limits

If too many wrong tokens come from one address, tokens from it are refused for a while with **429**, so tokens can't be
guessed. A working token is never limited, however often it's used.
