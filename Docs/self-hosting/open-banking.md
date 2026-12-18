# Your bank connection

FinTrack connects to your banks through an open banking service, [TrueLayer](https://truelayer.com),
[Enable Banking](https://enablebanking.com) or [Plaid](https://plaid.com). You need your own credentials with at least
one of them. Set up more than one and you choose, bank by bank.

TrueLayer is the one FinTrack is built around and gives the most. The other two fill gaps in which banks you can reach,
but each gives less, see [What you lose without TrueLayer](#what-you-lose-without-truelayer).

| | TrueLayer | Enable Banking | Plaid |
|---|---|---|---|
| Banks | UK and Europe | Europe, UK coverage unconfirmed | US and Canada, UK and Europe only on a paid plan |
| Standing orders and direct debits | Yes | No | No |
| Credit cards | Yes | Not yet | Yes |
| Pending transactions | Yes | Yes | Yes |
| Transaction types, e.g. card purchase or direct debit | Yes | No | No |
| Banks per sign in | Several | One | One, picked on Plaid's page |
| Also connect a bank through another service | Yes | Yes | No |
| How fresh a sync is | From the bank | From the bank | From Plaid, which checks the bank 1 to 4 times a day |

## TrueLayer

1. Sign up to the [TrueLayer console](https://console.truelayer.com) and create an app.
2. Put its client id and secret in `OPENBANKING_CLIENT_ID` and `OPENBANKING_CLIENT_SECRET`.
3. Add FinTrack's Bank connections page, e.g. `https://fintrack.example.com/ProviderSetup`, to the app's allowed
   redirect URIs. It's where you're sent back to when `FINTRACK_PUBLIC_URL` is set, and it finishes connecting by
   itself. To use another address, put it in `OPENBANKING_AUTH_REDIRECT_URL`, e.g. TrueLayer's own
   `https://console.truelayer.com/redirect-page`, which shows the access code for you to copy instead.
4. Put your public IP address in `OPENBANKING_PUBLIC_IP_ADDRESS`.

### Sandbox or live

The sandbox has test banks with made up data, handy for trying things out. Each has its own credentials.

| | `OPENBANKING_AUTH_URL` | `OPENBANKING_DATA_URL` |
|---|---|---|
| Sandbox | `https://auth.truelayer-sandbox.com/` | `https://api.truelayer-sandbox.com/data/` |
| Live | `https://auth.truelayer.com/` | `https://api.truelayer.com/data/` |

## Enable Banking

Enable Banking signs requests with a key of yours rather than a client secret.

1. Make a private key and a certificate for it, e.g.

   ```sh
   openssl req -new -x509 -days 3650 -nodes -newkey rsa:2048 -keyout fintrack.key -out fintrack.crt -subj "/CN=FinTrack"
   ```

2. Register an application in Enable Banking's Control Panel with the certificate. Put the application's id in
   `ENABLEBANKING_APPLICATION_ID`.
3. Put the private key where FinTrack can read it and its path in `ENABLEBANKING_PRIVATE_KEY_PATH`. With Docker, mount
   it into the container, the compose file has a commented out example. FinTrack won't start if it can't read it.
4. Add FinTrack's Bank connections page, e.g. `https://fintrack.example.com/ProviderSetup`, to the application's
   redirect URLs. It's where you're sent back to when `FINTRACK_PUBLIC_URL` is set, otherwise put it in
   `ENABLEBANKING_AUTH_REDIRECT_URL`.
5. Optionally, list the countries whose banks you want to see in `ENABLEBANKING_COUNTRIES`, e.g. `FI,SE`.

A new live application only reads accounts you've linked to it in the Control Panel, for your own personal use. A
sandbox application has its own id and test banks.

## Plaid

Plaid is for banks TrueLayer and Enable Banking don't reach, mostly American and Canadian ones. Plaid's free Trial
plan only covers the US and Canada. A UK or European bank needs one of Plaid's paid Custom plans.

1. Sign up to [Plaid's dashboard](https://dashboard.plaid.com) and copy your client id and the secret from
   **Developers**, **Keys**. The sandbox and production each have their own secret.
2. Put Plaid's address in `PLAID_BASE_URL`, `https://sandbox.plaid.com` for test banks or
   `https://production.plaid.com` for real ones, and the client id and the matching secret in `PLAID_CLIENT_ID` and
   `PLAID_SECRET`.
3. List the countries whose banks you want in `PLAID_COUNTRIES`, e.g. `US,CA`. Plaid isn't offered without them, and
   in production only the countries Plaid has given you access to work.
4. When you've finished on Plaid's page you're sent back to FinTrack's Bank connections page when
   `FINTRACK_PUBLIC_URL` is set, otherwise put the address in `PLAID_AUTH_REDIRECT_URL`.

In the sandbox, sign in to any test bank with the username `user_good` and the password `pass_good`.

## What you lose without TrueLayer

Enable Banking and Plaid get your accounts, balances and transactions into FinTrack, but some things only work through
TrueLayer.

### With either

- **No standing orders or direct debits.** Bills and the cash flow forecast can't pick up your regular payments from
  the bank, so add them yourself. A bank also connected through TrueLayer keeps TrueLayer's.
- **No transaction types.** TrueLayer says whether a transaction was a card purchase, a direct debit, a transfer and
  so on. The others don't, so their transactions show as unknown in a transaction's details, the Transactions page's
  category filter and exports.
- **One bank per sign in.** Connecting three banks is three trips through the service's pages.

### Only with Enable Banking

- **No credit cards yet.** Card accounts are left out.
- **Fewer syncs.** Many banks only let Enable Banking read your accounts a few times a day when you're not there, so
  a scheduled sync may miss some runs.
- **Your own accounts only on a new live application.** It only reads accounts you've linked to it in the Control
  Panel.

### Only with Plaid

- **Not up to the minute.** FinTrack reads what Plaid has stored, and Plaid checks each bank between one and four
  times a day. A purchase can take hours to show up, and balances are only as fresh as Plaid's last check.
- **History is limited to what the bank gives Plaid.** A new connection asks for two years, Plaid's most, and many
  banks give less. It can't be extended later without connecting the bank again.
- **You pick your bank on Plaid's page.** FinTrack lists one choice, **Your bank, picked on Plaid's page**, rather
  than each bank, with a plain bank icon until it's connected and your bank's logo comes through.
- **Can't be paired with another service.** Plaid only gives the last few digits of an account number, so a bank
  connected through Plaid can't be matched with the same bank through TrueLayer or Enable Banking, and **Also connect
  through** isn't offered for it. Connecting the same bank through Plaid and another service may add its accounts twice.
- **No consent end date from most banks.** FinTrack asks you to renew a year after connecting unless Plaid gives a
  date, and sooner if Plaid says the bank needs you to sign in again.
- **Spending categories, not transaction types.** Plaid's own categories, e.g. food and drink, are kept with each
  transaction, but they aren't FinTrack's categories.
- **It costs money outside the sandbox.** Plaid bills each connected bank every month for as long as it's connected.
  Its free Trial plan covers up to 10 banks, in the US and Canada. Removing the bank in FinTrack removes it at Plaid
  too, which stops the billing. Pausing its sync doesn't.

## Connecting a bank

On the Bank connections page, pick your banks and sign in to them in the new tab. When you've approved access you're
brought back to FinTrack, or shown an access code to paste back into it.

With more than one service set up, each bank says which one it goes through. Banks are signed in to together only
through TrueLayer, and picking one from another service starts the choice again. Plaid's choice is always at the top,
whatever you search for.

Your accounts then sync on a schedule.

### Through both

Under **Your banks**, **Also connect through** signs a bank in through another service too. It's only offered when
that service lists a bank by the same name, so never for Plaid. Pick the same bank from its list. Its accounts are
matched by sort code and account number, and transactions aren't added twice.

One of them syncs the bank, and the other stands by. If the one syncing runs out, the other takes over. Standing orders
and direct debits from TrueLayer are kept while Enable Banking syncs, as it doesn't give them.

## Renewing

Each bank sets how long its consent lasts. FinTrack reminds you 14 days before it runs out, and renewing is the same
sign in. A bank connected through two services is renewed through each on its own. Plaid rarely gives an end date,
see [Only with Plaid](#only-with-plaid).

## Pausing and removing

Each bank on the Bank connections page has a **Sync** switch. Turn it off to stop syncing a bank but keep everything
already in FinTrack. A paused bank isn't synced, and you aren't reminded to renew it. Turn it back on and it syncs
straight away, as long as its access hasn't ended.

The bin removes a bank and everything that came from it: its accounts and their transactions, balances, bills,
standing orders, direct debits and attachments. Payday allocations into its accounts, shares of them and money owed
for its payments go too. A savings goal that followed one of its accounts keeps its last balance and becomes one you
update yourself. Settle up payments it paid stay settled. It can't be undone.

Some things are left as they were:

- Budgets, rules and saved views that pick out its accounts stop matching them, but keep their other settings. Edit
  them if they now match nothing.
- Net worth history keeps its past totals, including what the bank held. From the next snapshot on it's left out.
- Connecting the same bank again later starts afresh, with a new connection and its history fetched again.

FinTrack tells each service the bank goes through to stop reading it first. If one can't be reached, the bank is
removed all the same and FinTrack says which, so you can end it in that service's dashboard.

