#!/bin/bash
# VNM Setup for macOS/Linux
set -e

# Default values
MODE="local"
CONTAINER_NAME="vnm-sqlserver"
SA_PASSWORD="${SA_PASSWORD:-}"
SQL_HOST="localhost"
SQL_PORT=1433
SQL_USER="sa"
DATABASE_DIR="../Database"
TIMEOUT_SECS=120
FORCE_RECREATE=false

# Parse arguments (simple)
while [[ $# -gt 0 ]]; do
  case $1 in
    -Mode)
      MODE="$2"; shift 2;;
    -ContainerName)
      CONTAINER_NAME="$2"; shift 2;;
    -SaPassword)
      SA_PASSWORD="$2"; shift 2;;
    -SqlHost)
      SQL_HOST="$2"; shift 2;;
    -SqlPort)
      SQL_PORT="$2"; shift 2;;
    -SqlUser)
      SQL_USER="$2"; shift 2;;
    -DatabaseDir)
      DATABASE_DIR="$2"; shift 2;;
    -TimeoutSecs)
      TIMEOUT_SECS="$2"; shift 2;;
    -ForceRecreate)
      FORCE_RECREATE=true; shift;;
    *)
      shift;;
  esac
done

if [[ -z "$SA_PASSWORD" ]]; then
    echo "ERROR: SA_PASSWORD environment variable is missing."
    exit 1
fi

echo "SQL password successfully loaded."

SQLCMD=""

for path in /opt/mssql-tools18/bin/sqlcmd /opt/mssql-tools/bin/sqlcmd; do
    if docker exec "$CONTAINER_NAME" test -x "$path"; then
        SQLCMD="$path"
        break
    fi
done

if [[ -z "$SQLCMD" ]]; then
    echo "ERROR: sqlcmd not found inside container."
    exit 1
fi

echo "Using sqlcmd: $SQLCMD"

# Wait for SQL Server readiness
echo "Waiting for SQL Server container ($CONTAINER_NAME) to be ready..."
for ((i=0;i<TIMEOUT_SECS;i++)); do
  if docker exec "$CONTAINER_NAME" "$SQLCMD" -S "$SQL_HOST,$SQL_PORT" -U "$SQL_USER" -P "$SA_PASSWORD" -C -Q "SELECT 1"; then
    echo "SQL Server is ready."
    break
  fi
  sleep 1
done

if [[ $i -eq $TIMEOUT_SECS ]]; then
  echo "SQL Server did not become ready in $TIMEOUT_SECS seconds."
  exit 1
fi

echo "SQL Server connection verified successfully."

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"

for file in VNM.sql VNM_TEST.sql Seed.sql; do
    docker cp "$SCRIPT_DIR/../Database/$file" \
        "$CONTAINER_NAME:/tmp/$file"
done

# Drop and recreate databases
for db in VNM VNM_TEST; do
  echo "Dropping and recreating $db..."
  docker exec "$CONTAINER_NAME" "$SQLCMD" \
  -S "$SQL_HOST,$SQL_PORT" -U "$SQL_USER" -P "$SA_PASSWORD" \
  -C -b -d master -Q "DROP DATABASE IF EXISTS [$db];"
echo "Seeding $db..."

docker exec "$CONTAINER_NAME" "$SQLCMD" \
    -S "$SQL_HOST,$SQL_PORT" \
    -U "$SQL_USER" -P "$SA_PASSWORD" -C -b \
    -d master -i "/tmp/${db}.sql"

docker exec "$CONTAINER_NAME" "$SQLCMD" \
    -S "$SQL_HOST,$SQL_PORT" \
    -U "$SQL_USER" -P "$SA_PASSWORD" -C -b \
    -d "$db" -i "/tmp/Seed.sql"
done

echo "Setup complete."
