# Your bank connection

FinTrack connects to your banks through an open banking service, [TrueLayer](https://truelayer.com) or
[Enable Banking](https://enablebanking.com). You need your own credentials with at least one of them. Set up both and
you choose, bank by bank, and a bank can be connected through both.

| | TrueLayer | Enable Banking |
|---|---|---|
| Banks | UK and Europe | Europe, UK coverage unconfirmed |
| Standing orders and direct debits | Yes | No |
| Credit cards | Yes | Not yet |
| Pending transactions | Yes | Yes |
| Banks per sign in | Several | One |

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

Many banks only let Enable Banking read your accounts a few times a day when you're not there, so a sync may miss
some runs.

## Connecting a bank

On the Bank connections page, pick your banks and sign in to them in the new tab. When you've approved access you're
brought back to FinTrack, or shown an access code to paste back into it.

With both services set up, each bank says which one it goes through. Banks are signed in to together only through
TrueLayer, and picking one from the other service starts the choice again.

Your accounts then sync on a schedule.

### Through both

Under **Your banks**, **Also connect through** signs a bank in through the other service too. It's only offered when
that service lists a bank by the same name. Pick the same bank from its list. Its accounts are matched by sort code and
account number, and transactions aren't added twice.

One of them syncs the bank, and the other stands by. If the one syncing runs out, the other takes over. Standing orders
and direct debits from TrueLayer are kept while Enable Banking syncs, as it doesn't give them.

## Renewing

Each bank sets how long its consent lasts. FinTrack reminds you 14 days before it runs out, and renewing is the same
sign in. A bank connected through both services is renewed through each on its own.
