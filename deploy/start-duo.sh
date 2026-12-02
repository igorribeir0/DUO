#!/bin/sh
set -eu
umask 077

# Only the dedicated directory is initialized. Never chown arbitrary config
# paths or recursively modify a mounted volume.
if [ "$(id -u)" = 0 ]; then
    if [ "${DataProtection__KeyPath:-}" = /data/keys ]; then
        if [ ! -d /data ] || [ -L /data ] || [ -L /data/keys ]; then
            echo "Invalid persistent key directory." >&2
            exit 1
        fi
        install -d -m 0700 -o app -g app /data/keys
    fi
    if [ "${Duo__PhotoDirectory:-}" = /data/photos ]; then
        if [ ! -d /data ] || [ -L /data ] || [ -L /data/photos ]; then
            echo "Invalid persistent photo directory." >&2
            exit 1
        fi
        install -d -m 0700 -o app -g app /data/photos
    fi
    if [ "${Duo__Admin__AuditDirectory:-}" = /data/admin-audit ]; then
        if [ ! -d /data ] || [ -L /data ] || [ -L /data/admin-audit ]; then
            echo "Invalid persistent audit directory." >&2
            exit 1
        fi
        install -d -m 0700 -o app -g app /data/admin-audit
    fi
    exec gosu app dotnet Duo.Api.dll --urls "http://0.0.0.0:${PORT:-8080}"
fi
exec dotnet Duo.Api.dll --urls "http://0.0.0.0:${PORT:-8080}"
