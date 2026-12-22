# Décisions à valider par Sakho

> **19/12/2026 : Sakho accepte les 12 valeurs proposées.** Elles sont codées comme **paramètres** (module
> Configuration, `ParametresParDefaut`, et `ReglesParDefaut` pour les seuils D1), jamais en dur : les changer ne
> demande pas de modifier le code. D5 (plan comptable) reste à confirmer avec l'expert-comptable avant la phase 4.
>
> **22/12/2026 : Sakho délègue le choix de D13 et D14** (« Je te laisse prendre le meilleur choix »). Retenu : la
> proposition déjà codée dans le lot 1 de la phase 3, avec la raison indiquée dans le tableau. Révisable par paramètre
> ou permission sans réécrire l'historique.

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
| D13 | Périmètre du CMP | **retenu (22/12/2026, choix délégué)** : par article **et par site** ; alternative écartée : un CMP unique par article et par société | la marge de chaque magasin reflète ses vrais coûts d'achat et de transport ; un transfert transporte le coût du site d'origine |
| D14 | Qui contrepasse un mouvement de stock | **retenu (22/12/2026, choix délégué)** : permission `stocks.contrepasser` (PDG, chef financier), jamais l'auteur du mouvement (RM-007) | séparation des tâches : celui qui saisit une erreur ne peut pas l'effacer seul, ce qui limite la fraude |
| D15 | Dérogation de crédit PDG (RM-501) | paramètre `credit.derogation.validite.heures` = **24 h**, à usage unique, pour un montant maximal ; le PDG la décide, jamais celui qui la demande | trop longue, une dérogation devient un plafond caché ; trop courte, le vendeur doit redemander |
| D16 | Seuil PDG des remboursements de provision (RM-504) | paramètre `provisions.remboursement.seuil.pdg` = **50 000 MRU** (matrice §3) ; au-delà, seul le PDG valide ; le seuil est figé au moment de la demande | sortie d'argent vers un client : principal risque de fraude sur les provisions |
| D17 | Webhooks de paiement simulés | format **interne** (JSON signé HMAC-SHA256, en-tête `X-Signature`, secret `Paiements:Simulation:SecretWebhook` hors dépôt) ; tout webhook est re-vérifié auprès du fournisseur avant confirmation ; URL par fournisseur et par société | le vrai format sera celui de chaque fournisseur (D6) : seul l'adaptateur changera |
