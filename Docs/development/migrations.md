# Migrations

After changing the model, add a migration:

```sh
dotnet ef migrations add <Name>
```

Check nothing's been missed:

```sh
dotnet ef migrations has-pending-model-changes
```

`.config/dotnet-ef.json` points `dotnet ef` at the migrations and startup projects, so these work from anywhere in the
repo. Options given on the command line win over it.

Migrations run when the app starts, so there's nothing else to do.

To encrypt a column that already holds values, mark the property `.Encrypted()`, and in the migration turn the column
into `text` and clear the table's `IntegrityTag`s. Values can't be encrypted in SQL, so the next start does it, before
it tags the rows again. `EncryptRemainingSettings` is an example. Such a migration can't be undone.
Read the generated migration before committing it,
especially anything that drops or renames a column.

To take back the last migration before it's committed, without a database running:

```sh
dotnet ef migrations remove --offline
```

The AI module has its own context and migrations, see [Modules](architecture.md#modules). Name its project in each
command:

```sh
dotnet ef migrations has-pending-model-changes --project Src/Modules/Ai/FinanceTracker.Ai \
  --startup-project Src/Modules/Ai/FinanceTracker.Ai
```

The EF tools are in the repo's tool manifest, at the same version as EF. Run `dotnet tool restore` if you don't have
them yet.
