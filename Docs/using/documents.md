# Documents

Keep photos and PDFs with the payment they're for: the receipt, a warranty or a claim made under it, a support chat
with the seller, or anything else you'd want to find again.

- [Adding a document](#adding-a-document)
- [What each one is](#what-each-one-is)
- [Looking at them](#looking-at-them)
- [What can be added](#what-can-be-added)
- [Shared accounts](#shared-accounts)
- [How they're kept](#how-theyre-kept)

## Adding a document

On **Transactions**, open a payment's menu and choose **Add a document**. On a phone it's under the transaction's
details. Choose what it is under **What it is**, then **Add a document**, and pick a file. On a phone you can take a
photo there and then.

It's saved as soon as you pick it. Add more the same way, up to 10 on one transaction.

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

## What can be added

- JPEG, PNG, WebP or HEIC photos, or PDFs.
- Up to 10 MB each.

FinTrack checks what a file is from what's in it, not from its name. A file that isn't one of these is refused, even
with a `.jpg` name. One added with the wrong extension is kept with the right one, so a PDF called `till.png` is
saved as `till.pdf`.

Files are kept exactly as added, not resized or changed.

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

Documents aren't in the **Your data** backup yet.
