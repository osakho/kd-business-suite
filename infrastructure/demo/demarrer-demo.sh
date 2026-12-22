#!/usr/bin/env bash
# Lance la démonstration locale (Docker requis). « --reinitialiser » efface les données fictives et recommence.
set -euo pipefail
cd "$(dirname "$0")/../docker"
adresse="http://localhost:${KD_PORT_DEMO:-4300}"

# Mot de passe SQL propre à ce poste, jamais commité (.env.demo est ignoré par git).
[ -f .env.demo ] || echo "SQL_SA_MOT_DE_PASSE=Kd1-$(od -An -tx1 -N16 /dev/urandom | tr -d ' \n')" > .env.demo

pile() { docker compose --env-file .env.demo -f docker-compose.demo.yml "$@"; }
if [ "${1:-}" = --reinitialiser ]; then pile down -v; fi
pile up -d --build

for _ in $(seq 1 60); do
  if curl -fs -o /dev/null "$adresse/health"; then echo "Prêt : $adresse"; exit 0; fi
  sleep 2
done
echo "L'application n'a pas répondu. Journal de l'API :" >&2
pile logs --tail 40 api >&2
exit 1
