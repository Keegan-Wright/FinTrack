# Documents

Keep photos and PDFs with the payment they're for: the receipt, a warranty or a claim made under it, a support chat
with the seller, or anything else you'd want to find again.

- [Adding a document](#adding-a-document)
- [What each one is](#what-each-one-is)
- [Looking at them](#looking-at-them)
- [The Documents page](#the-documents-page)
- [What can be added](#what-can-be-added)
- [Text from receipts](#text-from-receipts)
- [Shared accounts](#shared-accounts)
- [How they're kept](#how-theyre-kept)
- [In a backup](#in-a-backup)

## Adding a document

On **Transactions**, open a payment's menu and choose **Add a document**. On a phone it's under the transaction's
details. The dialog lists what's kept already, with **Add a document** underneath. Choose what it is under **What it
is**, then press **Choose a file** and pick one. On a phone you can take a photo there and then.

It's saved as soon as you pick it. Add more the same way, up to 10 on one transaction. Once it has 10, the dialog says
so instead.

Documents can be added once the bank has settled the payment. A pending one can be replaced when it settles, so it has
no menu item until then.

## What each one is

Each document is one of these:

- **Receipt**, the receipt for what was bought. New documents start as this.
- **Warranty**, a warranty, its terms or a claim made under it.
- **Support**, talking to the seller or maker about it, for example a support chat or emails.
- **Other**, anything else.

To change what one is, open its ⋮ menu in the dialog and choose, for example, **Mark as warranty**.

## Looking at them

A transaction with documents says what they are under **Tagged and linked**, for example "Receipt, warranty", and its
menu says how many, for example **Documents (2)**. Open it to see them:

- **Photos** show small. Tap one to see it whole, and again to make it small.
- **PDFs and HEIC photos** show an icon, as not every browser can show them. Download them to open them.

Each says what it is, its size and when it was added. The download button saves the file as it was added. **Delete**
is in its ⋮ menu. Deleting asks first, and the file goes for good.

## The Documents page

**Documents**, under **Money**, lists every payment with documents, or with a
[return or warranty date](returns-and-warranties.md):

- **Still covered** comes first. These can still be returned or are still under warranty, with the one ending
  soonest at the top.
- **Everything else** follows, newest first.

![The Documents page, with two payments still covered and one kept for its support chat](../images/documents-desktop.png)

Each payment shows its dates and its documents. Tap a document, or **Documents (2)**, to open them. Payments you can
change also have a button for their return and warranty dates.

Documents kept with a [renewal](renewals.md), such as an insurance policy, are listed under **With renewals**. Press
the renewal's name to go to it.

Like **Transactions**, it has the **Including household** or **Just me** switch. **Just me** leaves out accounts
shared with you and payments that belong to someone else in your household.

To narrow the list, pick one or more kinds, for example **Warranty** and **Other**. Tap a kind again to take it off.
With none picked, every kind shows. **Search documents**
looks in the payments' descriptions, the documents' file names and any [text read from a receipt](#text-from-receipts).

## What can be added

- JPEG, PNG, WebP or HEIC photos, or PDFs.
- Up to 10 MB each.

FinTrack checks what a file is from what's in it, not from its name. A file that isn't one of these is refused, even
with a `.jpg` name. One added with the wrong extension is kept with the right one, so a PDF called `till.png` is
saved as `till.pdf`.

Files are kept exactly as added, not resized or changed.

## Text from receipts

On an install with [AI chat](ai-chat.md), FinTrack reads the text of your receipts once you've turned AI on, so you can
search for what you bought. Search on **Transactions** or **Documents**, for example for "descaler", and the payment
whose receipt lists it shows.

- **PDFs** have their text taken out directly. A scanned PDF is only a picture, so it has none.
- **Photos** are read by your model on the install's own AI server, if it can see images. **Your profile** says whether
  yours can, under the model you chose. Photos wait until you choose one that can.
- **HEIC photos** can't be read.

Only documents marked **Receipt** are read, each once, the next time the receipt job runs. That's every 15 minutes
unless an admin changes it on **Automation**. Only ones you added are read, with your model. Nothing is sent outside FinTrack.

Open the documents to see what was read, under **What it says**. Models can misread things, so check the receipt itself
before relying on it.

The text is kept encrypted with the rest of the document, and is in a [backup](#in-a-backup)'s `documents.json`.

## Shared accounts

On an account someone shares with you, you see the documents on its transactions and can download them. Ones you
didn't add say who did. With changes allowed, you can add them, say what they are and delete them too.

When two copies of a joint account are merged, documents on the copy that's hidden move to the same transaction on
the one that's shown.

## How they're kept

Each file is encrypted with AES-256-GCM before it's saved, with its own key derived from your encryption key. File
names, and what each document is, are encrypted in the database like the rest of your data. See
[Encryption keys](../self-hosting/encryption-keys.md).

API tokens can read documents and download their files, but not add, change or delete them. See
[Reading your data from scripts and other apps](api-tokens.md).

## In a backup

Documents aren't in a backup unless you ask. On **Your data**, turn on **Include documents** before pressing
**Download backup**. They can make the backup much bigger. See [Your data](your-data.md#documents).
