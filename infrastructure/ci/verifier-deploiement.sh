#!/usr/bin/env bash
# Essai du script de déploiement : installation, mise à jour avec sauvegarde, puis version cassée → retour arrière.
# Usage : infrastructure/ci/verifier-deploiement.sh   (images kd/api:ci, kd/worker:ci, kd/web:ci construites avant)
set -euo pipefail
cd "$(dirname "$0")/.."

serveur="$(mktemp -d)"
v1="sha-$(printf '1%.0s' {1..40})" v2="sha-$(printf '2%.0s' {1..40})" cassee="sha-$(printf '3%.0s' {1..40})"
export KD_REGISTRE=kd KD_ESSAIS_SANTE=15
fin() {
  code=$?
  (cd "$serveur" && KD_VERSION="$v1" docker compose down -v --remove-orphans > /dev/null 2>&1) || true
  for v in "$v1" "$v2" "$cassee"; do docker rmi "kd/api:$v" "kd/worker:$v" "kd/web:$v" > /dev/null 2>&1 || true; done
  rm -rf "$serveur"
  exit "$code"
}
trap fin EXIT

cp deploiement/deployer.sh docker/docker-compose.deploiement.yml "$serveur/"
cat > "$serveur/.env" <<EOF
COMPOSE_PROJECT_NAME=kd-essai-deploiement
COMPOSE_FILE=docker-compose.deploiement.yml
KD_PORT_WEB=8089
SQL_SA_MOT_DE_PASSE=Kd1!$(od -An -tx1 -N16 /dev/urandom | tr -d ' \n')
KD_AUTH_AUTORITE=https://identite.invalid/realms/kd
EOF

for image in api worker web; do
  for v in "$v1" "$v2" "$cassee"; do docker tag "kd/$image:ci" "kd/$image:$v"; done
done
# Version cassée : une API qui s'arrête aussitôt, migrations comprises.
printf 'FROM kd/api:ci\nENTRYPOINT ["false"]\n' | docker build -q -t "kd/api:$cassee" - > /dev/null

verifier() { if [ "$2" = "$3" ]; then echo "OK  $1"; else echo "ÉCHEC  $1 : attendu $3, obtenu $2" >&2; exit 1; fi; }
sauvegardes() { (cd "$serveur" && KD_VERSION="$v1" docker compose exec -T sqlserver sh -c 'ls /var/opt/mssql/sauvegardes 2> /dev/null | wc -l') | tr -d ' '; }
image_api() { docker inspect -f '{{.Config.Image}}' "$(cd "$serveur" && KD_VERSION="$v1" docker compose ps -q api)"; }

"$serveur/deployer.sh" "$v1"
verifier "première installation" "$(cat "$serveur/version-actuelle")" "$v1"
"$serveur/deployer.sh" "$v2"
verifier "mise à jour" "$(image_api)" "kd/api:$v2"
verifier "base sauvegardée avant la mise à jour" "$(sauvegardes)" 1
if "$serveur/deployer.sh" "$cassee"; then echo "ÉCHEC  la version cassée a été acceptée" >&2; exit 1; fi
verifier "retour à la version précédente" "$(image_api)" "kd/api:$v2"
verifier "version enregistrée inchangée" "$(cat "$serveur/version-actuelle")" "$v2"
verifier "l'ERP répond après le retour" "$(curl -s -o /dev/null -w '%{http_code}' http://127.0.0.1:8089/health)" 200
if "$serveur/deployer.sh" 'latest; id' 2> /dev/null; then echo "ÉCHEC  version invalide acceptée" >&2; exit 1; fi
echo "OK  version invalide refusée"
