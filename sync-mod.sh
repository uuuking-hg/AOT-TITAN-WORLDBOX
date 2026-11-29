#!/usr/bin/env bash
set -euo pipefail
here="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)"
if command -v pwsh.exe >/dev/null 2>&1; then
  pwsh.exe -NoProfile -File "$(cygpath -w "$here/sync-mod.ps1")" "$@"
else
  powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$(cygpath -w "$here/sync-mod.ps1")" "$@"
fi
