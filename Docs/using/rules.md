# Rules

A rule changes transactions as they arrive. For example, it can tag everything from your supermarket as Groceries,
or halve your phone bill with someone in your household. Find them under **Rules**.

## Making one

Press **New rule**, or open a transaction's menu and choose **Create rule from this** to start from what it says.

- **When.** What a transaction must look like, such as its description containing a word, its amount being over
  £50, or the account it's on. A rule can need all of these or any one of them.
- **Then.** What the rule does. Add as many actions as you like.

**Preview** shows which of your transactions the rule would change, and how, before anything is saved. **Save and
apply** saves it and runs it over the transactions you already have. **Save** on its own leaves those as they are,
and the rule only runs on new ones.

## What a rule can do

- **Add tag**
- **Mark as a transfer** or **Mark as not a transfer**
- **Hide bank classification**, for a classification from your bank you'd rather not see
- **Pay bill** or **Pay off debt**
- **Pay into asset**, see [Assets](assets.md#linking-transactions)
- **Running cost of asset**, see [Running costs](assets.md#running-costs)
- **Split off a part**, see [Splitting](#splitting)
- **Add note**, see [Notes](#notes)
- **Belongs to**, see [Who it belongs to](#who-it-belongs-to)

Rules run from top to bottom. Every rule that matches adds its tags. For a transfer, bill, debt, asset, split,
note or who it belongs to, the first rule to decide it wins. Drag a rule, or use its menu, to change the order. **Stop here** makes later
rules skip whatever this one matches.

## Splitting

Each **Split off a part** action is one part of the transaction. Choosing it adds a second part, half and half. Each
part has:

- **Share.** A percentage of the transaction. All the parts must add up to 100%.
- **Tag**, or no tag.
- **For**, which is you or someone in your household. Their part is money they owe you, and shows on
  [Settle up](settle-up.md).

The amounts are rounded to the penny, and the last part takes what's left. For example, three equal parts of £10.00
come out as £3.33, £3.33 and £3.34.

A split's tags replace the tags other rules would add. A rule only splits a transaction once it has settled, not
while it's pending. If the bank changes the amount, the rule splits it again at the new amount.

A part for someone in your household only works:

- on money out
- on your own rules, not one someone shares with you
- on an account that isn't joint. A joint account's spending is already shared.

Otherwise the rule doesn't split the transaction.

## Notes

**Add note** puts a note on each transaction the rule matches, such as "Weekly shop". A note you've written yourself
is left alone, see [Notes on transactions](notes.md).

## Who it belongs to

**Belongs to** says the transaction is one person's in your household, you or someone else. With **Just me**, what
belongs to someone else is left out, see [Your household](household.md#who-things-belong-to). It only works on your
own rules. If you've said yourself who a transaction belongs to, the rule leaves it alone.

## Your own changes come first

A rule never overrides something you've done yourself. If you tag, split, write a note on or say who a transaction
belongs to by hand, rules leave that alone. Putting a rule's split back together counts as your own change too, so the rule doesn't
split it again.

When you change or delete a rule, or turn it off, what it gave is taken back. Another rule that now matches takes
over. Deleting a tag, bill, debt, asset or household member takes it out of your rules too. A part for someone you've
deleted becomes yours, and a **Belongs to** for them is taken out.

## Shared rules

Rules can be shared with people you've linked with, under **Sharing**. A shared rule runs on the accounts its owner
can change. Its parts for the owner's household show as "Someone in their household".
