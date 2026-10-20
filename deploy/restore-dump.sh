#!/usr/bin/env bash
# Server side of ../push-db-to-server.bat. Restores a pg_dump -Fc file as the production npidata database.
#
#   bash ~/npi/restore-dump.sh <dump file> <client postgres major version>
#
# Safe order of events:
#   1. refuse to run while an import is running or the disk is too full
#   2. stop the API
#   3. restore into a SCRATCH database (npidata_new) as the production user, no owners and no ACLs from the dump
#   4. compare row counts with the <dump>.counts file written next to the dump on the source machine
#   5. only then swap: rename npidata -> npidata_old_<stamp>, npidata_new -> npidata
#   6. apply EF migrations (the code on the server may be newer than the dump) and start the API
# Any failure before step 5 leaves the live npidata untouched and restarts the API.
# SKIP_RESTORE=1 reuses an already restored npidata_new (after a failure in step 4) instead of restoring again.
# The old database is KEPT as npidata_old_<stamp> so the swap can be undone; drop it yourself once happy.
# The password is POSTGRES_PASSWORD from ~/npi/.env. It never leaves the server.
set -euo pipefail

DUMP="${1:?usage: restore-dump.sh <dump file> <client postgres major>}"
CLIENT_MAJOR="${2:-16}"
COMPOSE_DIR="${COMPOSE_DIR:-$HOME/npi}"
DC=(docker compose -f "$COMPOSE_DIR/docker-compose.yml")
STAMP="$(date -u +%Y%m%d%H%M%S)"
SCRATCH=npidata_new
OLD="npidata_old_$STAMP"

[ -f "$COMPOSE_DIR/.env" ] || { echo "No $COMPOSE_DIR/.env"; exit 1; }
set -a; . "$COMPOSE_DIR/.env"; set +a
[ -f "$DUMP" ] || { echo "Dump not found: $DUMP"; exit 1; }
[ "$CLIENT_MAJOR" -ge 17 ] || CLIENT_MAJOR=17   # never an older client than the server (postgres:17)

# </dev/null: "exec -T" would otherwise swallow the stdin of the counts loop below, so only the first table was ever checked.
psql_pg() { "${DC[@]}" exec -T postgres psql -U npidata -d "$1" -At -c "$2" </dev/null; }

API_STOPPED=0
cleanup() {
  rc=$?
  if [ $rc -ne 0 ] && [ "$API_STOPPED" = 1 ] && [ "${SWAPPED:-0}" = 0 ]; then
    echo "*** Failed before the swap: live npidata is untouched. Restarting the API."
    "${DC[@]}" start api || true
  fi
  [ $rc -eq 0 ] || echo "*** restore-dump.sh failed (exit $rc)"
}
trap cleanup EXIT

echo "=== [1/6] Pre-flight ==="
RUNNING="$(psql_pg npidata "SELECT count(*) FROM import_run WHERE status = 1" 2>/dev/null || echo 0)"
if [ "$RUNNING" != "0" ] && [ "${FORCE:-0}" != "1" ]; then
  echo "An import is running on the live database ($RUNNING run(s) with status Running). Stop it first (or FORCE=1)."
  exit 1
fi
DUMP_BYTES="$(stat -c %s "$DUMP")"
# /var/lib/docker itself is not readable by the deploy user, so measure the filesystem that holds it.
FREE_BYTES="$(df -B1 --output=avail /var/lib | tail -n 1 | tr -d ' ')"
FREE_BYTES="${FREE_BYTES:-0}"
echo "Dump: $DUMP_BYTES bytes; free on the docker filesystem: $FREE_BYTES bytes"
# The restored database is several times the compressed dump, and the old one stays until you drop it.
if [ "$FREE_BYTES" -lt $((DUMP_BYTES * 4)) ] && [ "${FORCE:-0}" != "1" ]; then
  echo "Less than 4x the dump size free on the docker filesystem. Free some space (or FORCE=1)."
  exit 1
fi
NET="$(docker inspect "$("${DC[@]}" ps -q postgres)" --format '{{range $k,$v := .NetworkSettings.Networks}}{{$k}}{{"\n"}}{{end}}' | grep '_default$' | head -1)"
[ -n "$NET" ] || { echo "Could not find the compose default network"; exit 1; }

echo "=== [2/6] Stopping the API ==="
"${DC[@]}" stop api
API_STOPPED=1

if [ "${SKIP_RESTORE:-0}" = "1" ]; then
  echo "=== [3/6] SKIP_RESTORE=1: reusing the existing $SCRATCH database ==="
  EXISTS="$(psql_pg postgres "SELECT count(*) FROM pg_database WHERE datname = '$SCRATCH'")"
  [ "$EXISTS" = "1" ] || { echo "$SCRATCH does not exist; run without SKIP_RESTORE."; exit 1; }
else
  echo "=== [3/6] Restoring into $SCRATCH (client postgres:$CLIENT_MAJOR-alpine on network $NET) ==="
  psql_pg postgres "DROP DATABASE IF EXISTS $SCRATCH WITH (FORCE)"
  psql_pg postgres "CREATE DATABASE $SCRATCH OWNER npidata"
  docker run --rm --network "$NET" -e PGPASSWORD="$POSTGRES_PASSWORD" \
    -v "$DUMP":/restore/dump:ro "postgres:${CLIENT_MAJOR}-alpine" \
    pg_restore -h postgres -U npidata -d "$SCRATCH" --no-owner --no-acl --exit-on-error -j 2 /restore/dump
fi

echo "=== [4/6] Comparing row counts with the source ==="
COUNTS="$DUMP.counts"
if [ -f "$COUNTS" ]; then
  while read -r table expected; do
    [ -n "$table" ] || continue
    actual="$(psql_pg "$SCRATCH" "SELECT count(*) FROM public.$table")"
    echo "$table: source $expected, restored $actual"
    if [ "$actual" != "$expected" ]; then
      echo "Count mismatch on $table. The live database was NOT changed."
      exit 1
    fi
  done < <(tr -d '\r' < "$COUNTS")   # the file is written by a Windows batch file: CRLF
else
  echo "No $COUNTS file: skipping the count check (not recommended)."
fi

echo "=== [5/6] Swapping $SCRATCH in as npidata (old one kept as $OLD) ==="
psql_pg postgres "SELECT pg_terminate_backend(pid) FROM pg_stat_activity WHERE datname IN ('npidata','$SCRATCH') AND pid <> pg_backend_pid()" >/dev/null
psql_pg postgres "ALTER DATABASE npidata RENAME TO $OLD"
psql_pg postgres "ALTER DATABASE $SCRATCH RENAME TO npidata"
SWAPPED=1

echo "=== [6/6] Applying migrations and starting the API ==="
"${DC[@]}" run --rm migrate
"${DC[@]}" start api
sleep 5
"${DC[@]}" ps
echo
echo "Done. Production npidata is now the restored copy."
echo "Previous database kept as $OLD. When you are satisfied:"
echo "  docker compose -f $COMPOSE_DIR/docker-compose.yml exec -T postgres psql -U npidata -d postgres -c 'DROP DATABASE $OLD'"
echo "To undo the swap instead: stop api, rename npidata -> npidata_bad, $OLD -> npidata, start api."
