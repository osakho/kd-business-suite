#!/usr/bin/env bash
# Essai de démarrage : lance la pile de déploiement avec les images construites et vérifie qu'elle répond.
# Usage : KD_REGISTRE=kd KD_VERSION=ci infrastructure/ci/verifier-demarrage.sh
set -euo pipefail
cd "$(dirname "$0")/../docker"

export KD_REGISTRE="${KD_REGISTRE:-kd}" KD_VERSION="${KD_VERSION:-ci}" KD_PORT_WEB="${KD_PORT_WEB:-8088}"
# Mot de passe jetable : la base est détruite à la fin de l'essai.
SQL_SA_MOT_DE_PASSE="Kd1!$(od -An -tx1 -N16 /dev/urandom | tr -d ' \n')"
export SQL_SA_MOT_DE_PASSE
# Adresse volontairement inexistante : l'essai vérifie le refus par défaut, pas la connexion OIDC.
export KD_AUTH_AUTORITE="https://identite.invalid/realms/kd"

pile() { docker compose -p kd-essai -f docker-compose.deploiement.yml "$@"; }
fin() {
  code=$?
  if [ "$code" -ne 0 ]; then pile ps -a || true; pile logs --no-color --tail 80 || true; fi
  pile down -v --remove-orphans > /dev/null 2>&1 || true
  exit "$code"
}
trap fin EXIT

base="http://localhost:$KD_PORT_WEB"
attendre_code() { # chemin, code attendu
  local obtenu=""
  for _ in $(seq 1 30); do
    obtenu="$(curl -s -o /dev/null -w '%{http_code}' "$base$1" || true)"
    if [ "$obtenu" = "$2" ]; then echo "OK  $1 → $2"; return 0; fi
    sleep 2
  done
  echo "ÉCHEC  $1 : attendu $2, obtenu $obtenu" >&2
  return 1
}

pile up -d --pull missing
attendre_code /health 200
attendre_code / 200
attendre_code /organisation 200                    # route Angular : renvoie index.html
attendre_code /api/v1/organisation/societes 401    # refus par défaut sans jeton

# Rejouer les migrations sur une base à jour ne doit rien casser (cas de chaque déploiement).
pile run --rm migrations
echo "OK  migrations rejouables"

if [ -z "$(pile ps -q --status running worker)" ]; then echo "ÉCHEC  le Worker ne tourne pas" >&2; exit 1; fi
echo "OK  Worker en marche"
