# Backups and upgrades

## Backups

Back up the database, the documents volume and your `.env` file. The database and documents can't be read without the
encryption keys in `.env`.

```sh
docker compose exec -T fintrack-postgres \
  sh -c 'PGPASSWORD="$POSTGRES_PASSWORD" pg_dump -U postgres -Fc FinTrackDb' > fintrack-$(date +%F).dump
```

The database asks for its password even from inside its container, so the command passes the container's own. Keep
the single quotes, they make `$POSTGRES_PASSWORD` the container's rather than your shell's.

Run it on a schedule and keep copies off the server. To restore:

```sh
docker compose exec -T fintrack-postgres \
  sh -c 'PGPASSWORD="$POSTGRES_PASSWORD" pg_restore -U postgres -d FinTrackDb --clean --if-exists' < fintrack.dump
```

Documents, the photos and PDFs kept with transactions, are files in the `FinTrack-Documents` volume, not the database.
Back them up at the same time, so the two match:

```sh
docker run --rm -v fintrack_FinTrack-Documents:/documents:ro -v "$PWD":/backup alpine \
  tar czf /backup/fintrack-documents-$(date +%F).tar.gz -C /documents .
```

Docker puts the compose project's name in front of the volume's, by default the name of the folder the compose file
is in. Swap `fintrack_` for yours, `docker volume ls` lists it. To restore, stop FinTrack, then:

```sh
docker run --rm -v fintrack_FinTrack-Documents:/documents -v "$PWD":/backup alpine \
  sh -c 'rm -rf /documents/* && tar xzf /backup/fintrack-documents.tar.gz -C /documents && chown -R 1654:1654 /documents'
```

The `chown` gives the files back to the user FinTrack runs as.

Each user can also download their own data from the Your data page.

## Upgrading

1. Back up the database.
2. Set `FINTRACK_VERSION` to the new release, keeping `-ai` on the end if you use [AI](ai.md).
3. Pull and restart.

   ```sh
   docker compose pull
   docker compose up -d
   ```

The database is updated on start. Older releases can't use it after that, so to roll back, restore your backup.
