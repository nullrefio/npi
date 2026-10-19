#!/usr/bin/env bash
# Nightly backup of the npidata database (PLAN-easy-wins.md W1.1). Run from cron on the server, for example:
#   30 2 * * *  /home/ubuntu/npi/backup.sh >> /home/ubuntu/npi/logs/backup.log 2>&1
#
# What it does
#   - pg_dump -Fc of npidata from the postgres container, WITHOUT the `stage` schema (the importer rebuilds it)
#   - keeps the 7 newest daily dumps and the 4 newest weekly dumps (the Sunday dump is copied to weekly/)
#   - checks the dump can be listed, and records row counts of key tables next to it (used by restore-test.sh)
#   - copies the dump off the host when OFFSITE_CMD is set
#   - on any failure, posts an alert to OPS_WEBHOOK_URL (when set) and exits non-zero
#
# Settings (environment): BACKUP_DIR (a disk other than the database volume), COMPOSE_DIR, OFFSITE_CMD, OPS_WEBHOOK_URL.
# OFFSITE_CMD runs with $FILE set to the dump path, e.g.  OFFSITE_CMD='aws s3 cp "$FILE" s3://my-bucket/npidata/'
# Raw source files in D:\npi\sources are not backed up: they can be downloaded again and their SHA-256 is on import_run.
set -euo pipefail

BACKUP_DIR="${BACKUP_DIR:-/var/backups/npidata}"
COMPOSE_DIR="${COMPOSE_DIR:-$HOME/npi}"
# shellcheck disable=SC1091
[ -f "$COMPOSE_DIR/.env" ] && { set -a; . "$COMPOSE_DIR/.env"; set +a; }
KEEP_DAILY=7
KEEP_WEEKLY=4
STAMP="$(date -u +%Y%m%d-%H%M%S)"
FILE="$BACKUP_DIR/daily/npidata-$STAMP.dump"

alert() {
  echo "ALERT: $1" >&2
  if [ -n "${OPS_WEBHOOK_URL:-}" ]; then
    curl -fsS -m 10 -H 'Content-Type: application/json' \
      -d "{\"text\":\"[npidata BackupFailed] $1\"}" "$OPS_WEBHOOK_URL" >/dev/null 2>&1 || true
  fi
}
trap 'alert "backup.sh failed at line $LINENO on $(hostname)"' ERR

psql_exec() { docker compose -f "$COMPOSE_DIR/docker-compose.yml" exec -T postgres psql -U npidata -d npidata -At -c "$1"; }

mkdir -p "$BACKUP_DIR/daily" "$BACKUP_DIR/weekly"

# Counts first, so the restore test can compare. (A count taken just before the dump can differ by a few rows if something
# writes in between; the restore test allows 1%.)
COUNTS="$FILE.counts"
for table in provider provider_taxonomy import_run; do
  echo "$table $(psql_exec "SELECT count(*) FROM public.$table")" >> "$COUNTS"
done

docker compose -f "$COMPOSE_DIR/docker-compose.yml" exec -T postgres \
  pg_dump -U npidata -d npidata -Fc --exclude-schema=stage > "$FILE.partial"
mv "$FILE.partial" "$FILE"

# A dump that cannot be listed is not a backup.
LISTED="$(docker compose -f "$COMPOSE_DIR/docker-compose.yml" exec -T postgres pg_restore --list < "$FILE" | wc -l)"
if [ "$LISTED" -lt 10 ]; then
  alert "the new dump $(basename "$FILE") lists only $LISTED entries"
  exit 1
fi

# The Sunday dump is also kept as a weekly one.
if [ "$(date -u +%u)" = "7" ]; then
  cp "$FILE" "$BACKUP_DIR/weekly/"
  cp "$COUNTS" "$BACKUP_DIR/weekly/"
fi

if [ -n "${OFFSITE_CMD:-}" ]; then
  export FILE
  bash -c "$OFFSITE_CMD"
fi

# Rotation: newest N kept in each folder (a dump and its .counts file go together).
prune() { # dir keep
  # `ls` fails when the folder has no dump yet (the weekly folder, on every day but Sunday); pipefail would turn that into a failed backup.
  { ls -1t "$1"/npidata-*.dump 2>/dev/null || true; } | tail -n "+$(($2 + 1))" | while read -r old; do rm -f "$old" "$old.counts"; done
}
prune "$BACKUP_DIR/daily" "$KEEP_DAILY"
prune "$BACKUP_DIR/weekly" "$KEEP_WEEKLY"

echo "backup ok: $FILE ($(du -h "$FILE" | cut -f1), $LISTED entries)"
