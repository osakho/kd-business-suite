#!/usr/bin/env bash
# Déploie une version de l'ERP sur ce serveur. Lancé par le pipeline (SSH) ou à la main :
#   /opt/kd-business/deployer.sh sha-<commit complet>
# Étapes : télécharger, sauvegarder la base, migrer, démarrer, vérifier ; en cas d'échec, revenir à la version précédente.
set -euo pipefail
cd "$(dirname "$0")"

version="${1:-}"
if ! [[ "$version" =~ ^sha-[0-9a-f]{40}$ ]]; then
  echo "Version attendue : sha-<commit complet>" >&2
  exit 2
fi
if [ ! -f .env ]; then
  echo "Fichier .env absent (voir .env.exemple)" >&2
  exit 2
fi

# Un seul déploiement à la fois sur ce serveur.
exec 9> .verrou
flock -n 9 || { echo "Un déploiement est déjà en cours" >&2; exit 3; }

precedente="$(cat version-actuelle 2> /dev/null || true)"

pile() { # version, puis arguments de docker compose
  local v="$1"
  shift
  KD_VERSION="$v" docker compose "$@"
}

en_bonne_sante() {
  for _ in $(seq 1 "${KD_ESSAIS_SANTE:-30}"); do
    if pile "$1" exec -T web wget -q -T 5 -O /dev/null http://127.0.0.1:8080/health 2> /dev/null \
      && [ -n "$(pile "$1" ps -q --status running worker)" ]; then return 0; fi
    sleep 2
  done
  return 1
}

sauvegarder() {
  if [ -z "$(pile "$version" ps -q --status running sqlserver)" ]; then
    # Une base existante mais arrêtée doit être sauvegardée aussi : on ne saute que la toute première installation.
    if [ -z "$precedente" ]; then echo "Première installation : rien à sauvegarder"; return 0; fi
    pile "$version" up -d --wait sqlserver
  fi
  local fichier
  fichier="/var/opt/mssql/sauvegardes/KdBusiness-$(date -u +%Y%m%dT%H%M%SZ).bak"
  # shellcheck disable=SC2016 # variables lues dans le conteneur
  pile "$version" exec -T -e FICHIER="$fichier" sqlserver bash -c '
    set -e
    mkdir -p /var/opt/mssql/sauvegardes
    export SQLCMDPASSWORD="$MSSQL_SA_PASSWORD"
    /opt/mssql-tools18/bin/sqlcmd -b -C -S localhost -U sa -Q "
      IF DB_ID(N'\''KdBusiness'\'') IS NOT NULL
      BEGIN
        BACKUP DATABASE KdBusiness TO DISK = N'\''$FICHIER'\'' WITH CHECKSUM, INIT;
        RESTORE VERIFYONLY FROM DISK = N'\''$FICHIER'\'' WITH CHECKSUM;
      END"
    find /var/opt/mssql/sauvegardes -name "KdBusiness-*.bak" -mtime +14 -delete'
  echo "Sauvegarde : $fichier"
}

echo "== Téléchargement de $version"
pile "$version" pull --policy missing
echo "== Sauvegarde"
sauvegarder
echo "== Mise en service (migrations d'abord)"
if pile "$version" up -d --remove-orphans && en_bonne_sante "$version"; then
  echo "$version" > version-actuelle
  echo "== $version est en service"
  exit 0
fi

echo "== ÉCHEC de $version" >&2
pile "$version" ps -a >&2 || true
pile "$version" logs --no-color --tail 60 migrations api worker web >&2 || true
if [ -n "$precedente" ]; then
  echo "== Retour à $precedente (la base n'est pas restaurée : une migration reste compatible avec la version d'avant)" >&2
  # --no-deps : ne pas rejouer les migrations de la version qui revient.
  if pile "$precedente" up -d --no-deps api worker web && en_bonne_sante "$precedente"; then
    echo "== $precedente est de nouveau en service" >&2
  else
    echo "== RETOUR ARRIÈRE EN ÉCHEC : intervention nécessaire" >&2
  fi
fi
exit 1
