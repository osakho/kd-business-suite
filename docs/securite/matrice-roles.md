# Matrice des rôles, permissions et validations

Actions (cahier §14) : **L** lire · **C** créer · **M** modifier · **V** valider · **A** annuler · **E** exporter ·
**K** clôturer. `—` = aucun accès. `(s)` = limité à son site / ses propres opérations. `(r)` = lecture restreinte
(sans montants détaillés ou données personnelles).

Toutes les permissions s'appliquent **par société** (affectation utilisateur × rôle × société). Principe :
moindre privilège, séparation des tâches (RM-007), aucun droit financier pour l'admin technique (RM-008).

## 1. Rôles

| Code | Rôle | Financier | MFA |
|---|---|---|---|
| PDG | Président-directeur général (validation ultime) | oui | oui |
| DIR | Direction (directeurs de société / magasin) | oui | oui |
| FIN | Chef financier | oui | oui |
| CCPT | Chef comptable | oui | oui |
| CPT | Comptable | oui | oui |
| ACH | Achats | oui | oui |
| VTE | Responsable ventes | oui | oui |
| CAIS | Caissier | oui | oui |
| MAG | Magasinier | non | recommandé |
| LOG | Logistique (planification livraisons) | non | recommandé |
| LIV | Livreur (mobile) | non | OTP appareil |
| BRQ | Responsable briqueterie | oui | oui |
| PROD | Production (opérateur usine) | non | recommandé |
| RH | Ressources humaines | oui | oui |
| AUD | Auditeur (lecture seule + enquêtes) | lecture | oui |
| ADM | Administrateur technique | **non, jamais** | oui |
| CLI | Client (boutique / app) | ses données | OTP |

## 2. Matrice permissions × ressources

| Ressource | PDG | DIR | FIN | CCPT | CPT | ACH | VTE | CAIS | MAG | LOG | LIV | BRQ | PROD | RH | AUD | ADM | CLI |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| Catalogue (fiches) | L E | L C M E | L E | L E | L | L C M | L | L | L | L | L | L | L | — | L E | — | L(catalogue public) |
| Prix de vente | L V E | L M V | L V | L | L | L | L M | L | — | — | — | L | — | — | L E | — | L(ses tarifs) |
| Prix d'achat / coûts | L E | L | L E | L E | L | L C M | — | — | — | — | — | L | — | — | L E | — | — |
| Mouvements de stock | L E | L E | L E | L E | L | L | L | — | L C(s) | L | — | L C(s) | C(s) | — | L E | — | — |
| Inventaires / ajustements | L V | L V | L V | L | L | — | — | — | C M(s) | — | — | C(s) | — | — | L E | — | — |
| Transferts entre dépôts | L V | L C V | L | L | — | — | L C | — | C(s) | L C | — | — | — | — | L | — | — |
| Fournisseurs | L V | L V | L V | L | L | L C M | — | — | — | — | — | L | — | — | L E | — | — |
| Demandes / bons de commande | L V A | L V A | L V | L | L | L C M A | — | — | L | — | — | L C | — | — | L E | — | — |
| Réceptions | L | L | L | L | L | L | — | — | L C | L | — | L C | — | — | L E | — | — |
| Factures fournisseurs / paiement | L V | L V | L C V | L C M | L C | L | — | — | — | — | — | — | — | — | L E | — | — |
| Ventes (POS) | L A E | L A E | L E | L E | L | — | L C A(s) | L C(s) | — | — | — | L C | — | — | L E | — | C(commande) L(s) |
| Remises au-delà du plafond rôle | V | V | V | — | — | — | V(≤ plafond VTE) | C(demande) | — | — | — | — | — | — | L | — | — |
| Retours / avoirs / remboursements | L V | L V | L V | L | L | — | L C | C(s) | C(retour physique) | — | — | — | — | — | L E | — | C(demande) |
| Clients / plafond de crédit | L V E | L M V | L M V | L | L | — | L C M | L C | — | L | L(r) | L | — | — | L E | — | L M(son profil) |
| Déblocage crédit exceptionnel | **V** | — | — | — | — | — | C(demande) | — | — | — | — | — | — | — | L | — | — |
| Provisions clients | L V E | L V | L V | L | L | — | L C | C(dépôt)(s) | — | — | — | — | — | — | L E | — | L |
| Remboursement de provision | V | V | V | — | — | — | C(demande) | — | — | — | — | — | — | — | L | — | C(demande) |
| Clôture journalière caisse | L V | L V | L V K | L | L | — | L V(s) | C K(s) | — | — | — | — | — | — | L E | — | — |
| Clôture hebdomadaire | L V K | L | L K | L V | L | — | L | — | — | — | — | — | — | — | L E | — | — |
| Dépôts bancaires / rapprochement | L V | L | L C V | L C M | L C | — | — | C(remise)(s) | — | — | — | — | — | — | L E | — | — |
| Comptabilité (écritures) | L E | L | L E | L C V A(contrepassation) K E | L C | — | — | — | — | — | — | — | — | — | L E | — | — |
| Charges / budgets | L V E | L C V | L C V E | L C | L C | — | — | — | — | — | — | L C | — | — | L E | — | — |
| RH / paie | L V | L | L(r) V | L | — | — | — | — | — | — | — | — | — | L C M E | L(r) | — | — |
| Briqueterie (OF, lots) | L E | L V | L | L | L | — | — | — | — | — | — | L C M V | L C(s) | — | L E | — | — |
| Location (matériel, contrats) | L V | L V | L | L | L | — | L C M | C(caution)(s) | L C(état des lieux) | — | — | — | — | — | L E | — | L(ses contrats) |
| Livraisons | L | L | L | — | — | — | L V | — | L C(préparation) | L C M V | L M(s) | — | — | — | L E | — | L(s) |
| Règles de validation / seuils | L V | L | L | — | — | — | — | — | — | — | — | — | — | — | L | — | — |
| Alertes / enquêtes antifraude | L C M K | L | L | L | — | — | — | — | — | — | — | — | — | — | L C M | — | — |
| Journal d'audit | L E | L | L | L | — | — | — | — | — | — | — | — | — | — | L E | L(technique, sans montants) | — |
| Utilisateurs et affectations | V | L | — | — | — | — | — | — | — | — | — | — | — | — | L | C M (hors rôles financiers sans V PDG) | — |
| Paramètres métier | L V | L | L | L | — | — | — | — | — | — | — | — | — | — | L | — | — |
| Paramètres techniques | — | — | — | — | — | — | — | — | — | — | — | — | — | — | L | L C M | — |
| Tableau de bord PDG / IA | L E | L(sa société) | L | L | — | — | L(ventes) | — | — | — | — | L(briqueterie) | — | — | L | — | — |

Remarque : l'ADM crée les comptes, mais **toute attribution d'un rôle financier** exige la validation du PDG
(sinon l'admin pourrait se donner des droits financiers indirectement).

## 3. Matrice des validations (seuils proposés, **à valider**)

Montants en MRU, par société. Les valeurs sont des propositions de départ : elles seront dans
`approvals.RegleValidation` et modifiables par le PDG seulement.

| Opération | Niveau 1 | Niveau 2 | PDG obligatoire si |
|---|---|---|---|
| Remise sur vente | VTE si ≤ 5 % | DIR si ≤ 10 % | > 10 % ou > 50 000 |
| Annulation de vente validée | VTE (même jour) | DIR | > 100 000 ou après clôture (→ avoir) |
| Remboursement client / provision | VTE | FIN | > 50 000 |
| Vente à crédit hors plafond / client bloqué | — | — | toujours |
| Bon de commande fournisseur | ACH | DIR | > 500 000 |
| Paiement fournisseur | FIN (après rapprochement 3 voies) | — | > 1 000 000 |
| Nouveau fournisseur / changement coordonnées bancaires | FIN | — | toujours pour les coordonnées bancaires |
| Ajustement d'inventaire | DIR | FIN | valeur d'écart > 100 000 |
| Écart de clôture de caisse | VTE si ≤ 1 000 | FIN | > 10 000 |
| Charge / dépense | FIN | DIR | > 200 000, ou fractionnement détecté |
| Modification de prix de vente | DIR | — | baisse > 15 % |
| Attribution de rôle financier | — | — | toujours |
| Réouverture / régularisation de période clôturée | CCPT | FIN | toujours |

## 4. Séparation des tâches (incompatibilités)

| Ne peut pas faire les deux | Raison |
|---|---|
| Créer une vente / valider sa propre remise | auto-validation |
| Commander / réceptionner / autoriser le paiement (même achat) | fraude fournisseur (RM-203) |
| Encaisser / valider la clôture de sa caisse | dissimulation d'écart |
| Compter l'inventaire (1er comptage) / 2e comptage | double comptage |
| Créer un fournisseur / le payer | fournisseur fictif |
| Administrer les comptes / détenir un rôle financier | RM-008 |
