#!/usr/bin/env bash
# Daily disk check for the server (PLAN-easy-wins.md W1.3): alerts when free space on the database volume or the backup disk
# falls below MIN_FREE_PERCENT (default 15). Run from cron, for example:
#   15 6 * * *  /home/ubuntu/npi/check-disk.sh >> /home/ubuntu/npi/logs/check-disk.log 2>&1
set -uo pipefail

MIN_FREE_PERCENT="${MIN_FREE_PERCENT:-15}"
COMPOSE_DIR="${COMPOSE_DIR:-$HOME/npi}"
# shellcheck disable=SC1091
[ -f "$COMPOSE_DIR/.env" ] && { set -a; . "$COMPOSE_DIR/.env"; set +a; }
BACKUP_DIR="${BACKUP_DIR:-/var/backups/npidata}"
# Docker named volumes live under /var/lib/docker; override when the Docker root is elsewhere.
PATHS="${CHECK_PATHS:-/var/lib/docker $BACKUP_DIR}"
status=0

for path in $PATHS; do
  [ -d "$path" ] || { echo "skip $path (not a folder here)"; continue; }
  used="$(df --output=pcent "$path" | tail -n 1 | tr -dc '0-9')"
  free=$((100 - used))
  echo "$path ${free}% free"
  if [ "$free" -lt "$MIN_FREE_PERCENT" ]; then
    status=1
    msg="Low disk space on $path: ${free}% free (threshold ${MIN_FREE_PERCENT}%) on $(hostname)"
    echo "ALERT: $msg" >&2
    if [ -n "${OPS_WEBHOOK_URL:-}" ]; then
      curl -fsS -m 10 -H 'Content-Type: application/json' -d "{\"text\":\"[npidata DiskLow] $msg\"}" "$OPS_WEBHOOK_URL" >/dev/null 2>&1 || true
    fi
  fi
done
exit $status
