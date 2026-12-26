#!/usr/bin/env bash
# Monthly restore test (PLAN-easy-wins.md W1.1). Restores the newest daily dump into a scratch database, runs the migration
# runner against it (a restored database must be one the current code can migrate), and compares row counts with the counts
# recorded by backup.sh. Run from cron, for example:
#   0 4 1 * *  /home/ubuntu/npi/restore-test.sh >> /home/ubuntu/npi/logs/restore-test.log 2>&1
#
# On success it writes the date to $BACKUP_DIR/restore-test.last and prints the line to copy into deploy/AGENTS.md
# ("Last successful restore test"). On failure it posts an alert to OPS_WEBHOOK_URL (when set) and exits non-zero.
set -euo pipefail

BACKUP_DIR="${BACKUP_DIR:-/var/backups/npidata}"
COMPOSE_DIR="${COMPOSE_DIR:-$HOME/npi}"
# shellcheck disable=SC1091
[ -f "$COMPOSE_DIR/.env" ] && { set -a; . "$COMPOSE_DIR/.env"; set +a; }
SCRATCH="npidata_restoretest"
TOLERANCE_PERCENT=1
COMPOSE="docker compose -f $COMPOSE_DIR/docker-compose.yml"

alert() {
  echo "ALERT: $1" >&2
  if [ -n "${OPS_WEBHOOK_URL:-}" ]; then
    curl -fsS -m 10 -H 'Content-Type: application/json' \
      -d "{\"text\":\"[npidata BackupFailed] $1\"}" "$OPS_WEBHOOK_URL" >/dev/null 2>&1 || true
  fi
}
cleanup() { $COMPOSE exec -T postgres psql -U npidata -d postgres -c "DROP DATABASE IF EXISTS $SCRATCH" >/dev/null 2>&1 || true; }
trap 'alert "restore-test.sh failed at line $LINENO on $(hostname)"; cleanup' ERR

DUMP="$(ls -1t "$BACKUP_DIR"/daily/npidata-*.dump 2>/dev/null | head -n 1 || true)"
if [ -z "$DUMP" ]; then
  alert "restore test found no daily dump in $BACKUP_DIR/daily"
  exit 1
fi
echo "restoring $DUMP"

cleanup
$COMPOSE exec -T postgres psql -U npidata -d postgres -c "CREATE DATABASE $SCRATCH" >/dev/null
$COMPOSE exec -T postgres pg_restore -U npidata -d "$SCRATCH" --no-owner --exit-on-error < "$DUMP"

# The migration runner must accept the restored database (it applies nothing when the dump is current).
$COMPOSE run --rm -e "ConnectionStrings__Default=Host=postgres;Port=5432;Database=$SCRATCH;Username=npidata;Password=${POSTGRES_PASSWORD:?set POSTGRES_PASSWORD (it is in $COMPOSE_DIR/.env)}" migrate

# Row counts against the sidecar written at backup time.
while read -r table expected; do
  actual="$($COMPOSE exec -T postgres psql -U npidata -d "$SCRATCH" -At -c "SELECT count(*) FROM public.$table")"
  allowed=$(( expected * TOLERANCE_PERCENT / 100 ))
  diff=$(( actual > expected ? actual - expected : expected - actual ))
  echo "$table: expected $expected, restored $actual"
  if [ "$diff" -gt "$allowed" ]; then
    alert "restore test: $table has $actual rows, the backup recorded $expected"
    cleanup
    exit 1
  fi
done < "$DUMP.counts"

cleanup
date -u +%Y-%m-%d > "$BACKUP_DIR/restore-test.last"
echo "restore test ok. Record in deploy/AGENTS.md: Last successful restore test: $(cat "$BACKUP_DIR/restore-test.last")"
