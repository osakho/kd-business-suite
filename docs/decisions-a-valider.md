# Décisions à valider par Sakho

> **19/12/2026 : Sakho accepte les 12 valeurs proposées.** Elles sont codées comme **paramètres** (module
> Configuration, `ParametresParDefaut`, et `ReglesParDefaut` pour les seuils D1), jamais en dur : les changer ne
> demande pas de modifier le code. D5 (plan comptable) reste à confirmer avec l'expert-comptable avant la phase 4.

Le cahier demande de signaler ces points avant de développer (instruction finale). Tant qu'un point n'est pas
validé, le code utilise la **valeur proposée** comme paramètre modifiable, jamais en dur.

| # | Sujet | Proposition | Pourquoi ça compte |
|---|---|---|---|
| D1 | Seuils PDG | voir [matrice des validations](securite/matrice-roles.md#3-matrice-des-validations-seuils-proposés-à-valider) | trop bas = PDG submergé ; trop haut = fraude possible |
| D2 | Règles de crédit client | plafond par client, échéance 30 jours, blocage automatique à 15 jours de retard | trésorerie et créances douteuses |
| D3 | Clôture journalière | ouverture 18 h 30, ventes encore possibles jusqu'à la validation, opérations après validation → journée suivante | traitement des transactions en cours (RM-304) |
| D4 | Clôture hebdomadaire | samedi 20 h, validée par chef comptable puis PDG | — |
| D5 | Conformité comptable mauritanienne | plan comptable à confirmer avec l'expert-comptable (plan comptable mauritanien ou référentiel utilisé par le cabinet), TVA, IMF/BIC, retenues | obligations légales ; je ne peux pas l'inventer |
| D6 | Paiements mobiles | simulation de Bankily, Masrvi, Seddad, BIMBANK jusqu'à obtention des accès marchands officiels | ne pas inventer d'API |
| D7 | Méthode de valorisation des stocks | coût moyen pondéré (CMP) | calcul de la marge brute |
| D8 | Format de numérotation | `{SOCIETE}-{TYPE}-{ANNEE}-{6 chiffres}` ex. `KDM-FAC-2027-000123` | unicité et lisibilité |
| D9 | Hébergement | cloud (région proche) vs serveur local à Nouakchott + sauvegarde externe | coût, latence, coupures |
| D10 | Fournisseur d'identité | Keycloak auto-hébergé (gratuit) ou Microsoft Entra ID | coût, MFA par SMS/application |
| D11 | Monorepo (ADR-0001) | un dépôt au départ, séparation possible plus tard | conforme à l'esprit du §16 sans la complexité au début |
| D12 | Caisse hors ligne | à définir en phase 3 | continuité des ventes en cas de coupure |
| D13 | Périmètre du CMP | par article **et par site** (lot 1, phase 3) ; alternative : un CMP unique par article et par société | marge par magasin vs simplicité comptable |
| D14 | Qui contrepasse un mouvement de stock | permission `stocks.contrepasser` (PDG, chef financier), jamais l'auteur du mouvement (RM-007) | correction des erreurs de saisie sans fraude |
