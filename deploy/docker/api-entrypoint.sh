#!/bin/sh
# Start-up wrapper of the API image. Hosts that hand out the database as separate values (Render Blueprint, see
# render.yaml) set ZEBDA_DB_*; they are composed into the key/value connection string Npgsql needs (it does not accept
# postgresql:// URLs). A ConnectionStrings__Zebda that is already set always wins (Docker Compose, local runs).
set -eu

if [ -z "${ConnectionStrings__Zebda:-}" ] && [ -n "${ZEBDA_DB_HOST:-}" ]; then
    # Single quotes protect ; and = in the password; a quote inside it is doubled.
    password=$(printf '%s' "${ZEBDA_DB_PASSWORD:?ZEBDA_DB_PASSWORD is required with ZEBDA_DB_HOST}" | sed "s/'/''/g")
    ConnectionStrings__Zebda="Host=${ZEBDA_DB_HOST};Port=${ZEBDA_DB_PORT:-5432};Database=${ZEBDA_DB_NAME:?ZEBDA_DB_NAME is required with ZEBDA_DB_HOST};Username=${ZEBDA_DB_USER:?ZEBDA_DB_USER is required with ZEBDA_DB_HOST};Password='${password}'"
    export ConnectionStrings__Zebda
    unset password ZEBDA_DB_PASSWORD
fi

# exec: dotnet replaces the shell, so it receives SIGTERM and shuts down gracefully.
exec dotnet Zebda.Api.dll "$@"
