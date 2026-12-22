#!/usr/bin/env bash
# Échoue si un DbContext a changé sans migration. Les contextes sont découverts : un nouveau module est couvert d'office.
# Usage : infrastructure/ci/verifier-migrations.sh [Release|Debug]   (la solution doit déjà être construite)
set -euo pipefail
configuration="${1:-Release}"
cd "$(dirname "$0")/../../backend"

mapfile -t contextes < <(find src -name '*DbContext.cs' ! -name 'ModuleDbContext.cs' -not -path '*/obj/*' | sort)
if [ "${#contextes[@]}" -eq 0 ]; then
  echo "Aucun DbContext trouvé : la découverte est cassée." >&2
  exit 1
fi

dotnet tool restore
echec=0
for fichier in "${contextes[@]}"; do
  projet="$(dirname "$fichier")"
  while ! compgen -G "$projet/*.csproj" > /dev/null; do projet="$(dirname "$projet")"; done
  contexte="$(basename "$fichier" .cs)"
  echo "== $contexte ($projet)"
  dotnet ef migrations has-pending-model-changes --no-build --configuration "$configuration" -p "$projet" -c "$contexte" || echec=1
done
exit "$echec"
