#!/usr/bin/env bash
# Daily: encrypted copy of the database, encryption keys, uploaded media and Fawzy's files. Keeps 14 days.
set -euo pipefail
umask 077
set -a; . /opt/pharos/secrets/backup.env; set +a
stamp=$(date +%Y%m%d-%H%M%S); work=$(mktemp -d); trap 'rm -rf "$work"' EXIT
docker run --rm -i -e PGPASSWORD -e PGSSLMODE=require postgres:17-alpine \
  pg_dump -h "$PGHOST" -p "$PGPORT" -U "$PGUSER" -d postgres -n pharos --no-owner --no-privileges > "$work/pharos.sql"
[ "$(grep -c '^COPY pharos\.' "$work/pharos.sql")" -ge 40 ] || { echo "dump looks incomplete" >&2; exit 1; }
tar -C /opt/pharos/data -cf "$work/data.tar" keys knowledge content-assets
mkdir -p /opt/pharos/backups
tar -C "$work" -cz pharos.sql data.tar | openssl enc -aes-256-cbc -pbkdf2 -iter 210000 -salt -pass file:/opt/pharos/secrets/backup_passphrase \
  -out "/opt/pharos/backups/pharos-$stamp.tar.gz.enc"
openssl enc -d -aes-256-cbc -pbkdf2 -iter 210000 -pass file:/opt/pharos/secrets/backup_passphrase -in "/opt/pharos/backups/pharos-$stamp.tar.gz.enc" | tar -tz >/dev/null
find /opt/pharos/backups -name 'pharos-*.enc' -mtime +14 -delete
echo "$(date -Is) backup ok: pharos-$stamp.tar.gz.enc $(stat -c %s "/opt/pharos/backups/pharos-$stamp.tar.gz.enc") bytes"
