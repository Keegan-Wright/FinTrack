# Asking about your money

Where FinTrack runs with chat turned on, you can ask questions about your money in plain words, e.g. how much you spent
on groceries this month.

It runs on the same install as FinTrack, so your data doesn't go to an outside AI provider. It can only read, and only
what you can see in FinTrack. It can draft a rule or a saved view for you, but only you can save one. It can't change
anything or make payments.

## Turning it on

On **Your profile**, turn on **Use AI**. **AI** then shows in the menu, under **Insights**, and the app bar. If there's
no switch, or **AI** doesn't show, chat is off on your install.

## Asking

Type a question and press **Ask**, or Enter on a keyboard. Shift+Enter starts a new line. The answer shows as it's
worked out, and **Stop** ends it.

- Say which dates you mean, e.g. "in May" or "this year". Without any, a model may use all of your history.
- Use your tag names where you can. Without one that fits, a model picks for you, or asks.
- Name a bank, an account or a shop to narrow it down, e.g. "at Corner Grocer on my Example Bank accounts". The start of
  a bank's name is enough.
- You can ask about your banks, accounts and balances, transactions, spending insights, health figures, bills, budgets,
  debts, savings goals, net worth and where it could get to, what your assets cost to own, renewals, calendar, pay,
  payday allocation, cash flow forecast, rules, money owed to you,
  settling up with your household and unusual activity. [What it can read](ai-clients.md#what-it-can-read) is the same as for AI clients.
- You can have one answer on its way at a time. Moving to another chat stops it, and what had arrived is kept.

![A question answered, with what it was worked out from](../images/ai-chat-desktop.png)

## Rules and saved views

Ask for a rule or a saved view in plain words, e.g. "tag anything from Corner Grocer as Groceries" or "keep my eating
out over the last 3 months as a view". The answer says what it drafted, and the button under it opens it:

- **Check and save the rule** opens the rule editor with the rule filled in, and previews what it would change. Nothing
  is kept until you press **Save**.
- **Check and save the view** opens your transactions with its filters on, and asks what to call it. Nothing is kept
  until you press **OK**.

Change anything you like before saving, or cancel.

## Checking an answer

**Answers can be wrong.** Under each one, FinTrack shows you how to check it:

- **Sources** are what the model looked up, and for which tags and dates. They're taken from the lookup itself, not from
  what the model says. Each opens its page, transactions and reports with the same filters and bills and budgets on the
  same month. The filters aren't sent to the server in the address, so they don't reach its logs.
- **Data** under a source is what the model was given to answer from.
- **Amounts** are looked for in that data. A tick means the amount is there. It doesn't mean it's the right one for your
  question. A warning means it isn't there, so the model worked it out or got it wrong.
- **Nothing was found** means nothing matched, so a zero isn't an answer.
- **There's no such tag** or **bank** means the model asked for one you don't have, and was turned away.

A transaction counts under every tag it has, so amounts for different tags can't be added up.

Below that are the model, when it answered, how long it took and how many tokens it read and wrote.

## Models

Whoever runs FinTrack chooses the models you can use. Pick your usual one on **Your profile**. With more than one, you
can change it for any question beside the **Ask** button.

A model that can see images also reads the text of your receipts, so you can search for what you bought. See
[Text from receipts](documents.md#text-from-receipts).

**Think first** has the model think before it answers. Turn it off for faster answers that are more often wrong. It's
kept with each chat, on to start with, and only shows for models that can do either.

## Your chats

Your chats are listed beside the one that's open, or under **Conversations** on a phone or tablet. Open one to carry on.
Use a chat's menu to rename or delete it, or **Delete all** to remove them all.

Chats are kept, encrypted, until you delete them. They're in your [backup](your-data.md#backup). Turning AI off keeps
them, and you can still read and delete them at `/Ai`.
