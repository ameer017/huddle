#!/usr/bin/env bash
set -euo pipefail

root_dir="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$root_dir"

if [[ ! -f .env ]]; then
  echo "Missing .env. Copy .env.example to .env and fill in local values." >&2
  exit 1
fi

set -a
# shellcheck disable=SC1091
source .env
set +a

required_vars=(
  POSTGRES_HOST
  POSTGRES_PORT
  POSTGRES_DB
  POSTGRES_USER
  POSTGRES_PASSWORD
  REDIS_HOST
  REDIS_PORT
  REDIS_PASSWORD
)

for name in "${required_vars[@]}"; do
  if [[ -z "${!name:-}" ]]; then
    echo "Missing required environment variable: ${name}" >&2
    exit 1
  fi
done

echo "Checking PostgreSQL at ${POSTGRES_HOST}:${POSTGRES_PORT}..."
docker compose exec -T postgres \
  pg_isready -h 127.0.0.1 -U "$POSTGRES_USER" -d "$POSTGRES_DB"

echo "Checking Redis at ${REDIS_HOST}:${REDIS_PORT}..."
redis_ping="$(docker compose exec -T redis redis-cli -a "$REDIS_PASSWORD" ping | tr -d '\r')"
if [[ "$redis_ping" != "PONG" ]]; then
  echo "Redis ping failed: ${redis_ping}" >&2
  exit 1
fi

echo "Local infrastructure is healthy."
