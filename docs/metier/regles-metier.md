# Règles métier — KD Business Suite

Source : *Prompt Master KD Business Suite* (cahier, 18 sections). Chaque règle a un identifiant stable `RM-xxx`
pour être citée dans le code, les tests, les PR et le backlog. Une règle ne change qu'avec validation de Sakho.

Légende statut : **F** = figée (issue du cahier), **AV** = à valider (paramètre ou interprétation à confirmer, voir
[decisions-a-valider.md](../decisions-a-valider.md)).

## Principes transverses

| ID | Règle | Statut |
|---|---|---|
| RM-001 | Aucune opération non tracée : toute écriture métier produit une entrée d'audit (auteur, date **serveur**, session, corrélation, motif, ancienne/nouvelle valeur pertinente). | F |
| RM-002 | Rien n'est supprimé physiquement pour les données financières, stocks et documents à conserver. Correction = contrepassation ou régularisation tracée. | F |
| RM-003 | Isolation multi-sociétés : un utilisateur ne voit et ne modifie que les sociétés auxquelles il est rattaché. Toute requête est filtrée par `SocieteId`. La consolidation Groupe est en lecture seule. | F |
| RM-004 | Ne jamais promettre une absence absolue de fraude ; le système réduit et détecte. | F |
| RM-005 | Les montants sont en `decimal(19,4)` (MRU par défaut) ; jamais de `float`. Les taux de change sont datés et configurables. | F |
| RM-006 | Les dates métier sont stockées en UTC et affichées en heure de Nouakchott (UTC+0, `Africa/Nouakchott`). | F |
| RM-007 | Séparation des tâches : la personne qui crée une opération sensible ne peut pas la valider. | F |
| RM-008 | L'administrateur technique n'a aucun droit financier (ni lire les montants détaillés, ni valider, ni clôturer). | F |
| RM-009 | L'IA aide à détecter et à répondre ; elle ne prend jamais de décision financière irréversible et ne répond qu'à partir de données vérifiables, dans les permissions de l'utilisateur. | F |
| RM-010 | Ne jamais déclarer achevée une intégration ou fonctionnalité non testée. Les API de paiement sont simulées jusqu'à accès officiel. | F |

## Stocks (cahier §3–4)

| ID | Règle | Statut |
|---|---|---|
| RM-101 | Le stock d'un article est la **somme de ses mouvements** ; aucun ajustement direct de quantité. | F |
| RM-102 | Types de mouvement : entrée achat, sortie vente, retour client, retour fournisseur, transfert (sortie + entrée liées), casse, location sortie/retour, ajustement d'inventaire, consommation interne, production (entrée produit fini / sortie matière). | F |
| RM-103 | Chaque mouvement porte : horodatage serveur, acteur, motif, justificatif (référence document), dépôt/emplacement. | F |
| RM-104 | Un ajustement d'inventaire passe par un comptage (double comptage si écart > seuil) puis validation. | AV (seuil) |
| RM-105 | Conversion d'unités par table de conversion par article (ex. 1 tonne de fer Ø12 = N barres) ; la quantité de référence est stockée dans l'unité de base. | F |
| RM-106 | Stock négatif interdit (sauf paramétrage explicite par société, audité). Vente simultanée du dernier article : une seule réussit (contrôle de concurrence). | F |
| RM-107 | Alerte de seuil → achats, chef financier, responsable ventes, chef comptable, PDG, avec escalade si non traitée. | AV (délais d'escalade) |

## Achats (cahier §4)

| ID | Règle | Statut |
|---|---|---|
| RM-201 | Chaîne : demande → consultation → comparaison → bon de commande → validation → réception → contrôle facture → autorisation de paiement → paiement. | F |
| RM-202 | Rapprochement à trois voies commande–réception–facture avant autorisation de paiement. | F |
| RM-203 | Commande, réception et autorisation de paiement sont faites par trois personnes différentes. | F |
| RM-204 | Création ou modification d'un fournisseur (notamment RIB/compte mobile) = opération sensible validée. | F |

## Ventes, caisses et clôtures (cahier §5)

| ID | Règle | Statut |
|---|---|---|
| RM-301 | Moyens de paiement : espèces, Bankily, Masrvi, Seddad, BIMBANK, virement, mixte, crédit, provision. | F |
| RM-302 | Remise au-delà du plafond du rôle → validation. Annulation et remboursement → validation et motif obligatoire. | AV (plafonds) |
| RM-303 | Clôture journalière à partir de **18 h 30** (Nouakchott) : comptage réel par moyen de paiement vs théorique, écarts justifiés, validation. | F |
| RM-304 | Une transaction en cours à l'ouverture de la clôture se termine dans la session ; une opération tardive après clôture est rattachée à la journée suivante. | AV |
| RM-305 | Clôture hebdomadaire consolidée chaque **samedi à partir de 20 h**. | F |
| RM-306 | Une période clôturée est verrouillée ; toute correction est une régularisation tracée sur une période ouverte. | F |
| RM-307 | Une confirmation de paiement est idempotente : une double confirmation ne crée pas deux encaissements. | F |

## Trésorerie et comptabilité (cahier §6)

| ID | Règle | Statut |
|---|---|---|
| RM-401 | Un dépôt bancaire est un **transfert** caisse → banque, jamais un second chiffre d'affaires. | F |
| RM-402 | Chaque dépôt a référence, origine, justificatif, statut et rapprochement avec relevé. | F |
| RM-403 | Écritures comptables immuables, équilibrées (débit = crédit), corrections par contrepassation. | F |
| RM-404 | Marge brute = CA net − coût des marchandises vendues. Résultat net = produits − charges − ajustements. On distingue ventes, encaissements, trésorerie et bénéfice. | F |
| RM-405 | Plan comptable et taxes paramétrables, à valider selon les obligations mauritaniennes. | AV |

## Clients, crédits et provisions (cahier §7)

| ID | Règle | Statut |
|---|---|---|
| RM-501 | Vente à crédit refusée si plafond dépassé ou client bloqué, sauf validation exceptionnelle PDG. | AV (plafonds) |
| RM-502 | Une provision est une **dette envers le client** tant qu'elle n'est pas consommée. Exemple de référence : 20 000 + 30 000 + 50 000 MRU déposés, achat 65 000 → solde 35 000 MRU. | F |
| RM-503 | Consommation de provision concurrente : le solde ne devient jamais négatif. | F |
| RM-504 | Remboursement de provision = opération autorisée et validée. | F |

## Briqueterie et location (cahier §8)

| ID | Règle | Statut |
|---|---|---|
| RM-601 | Ordre de fabrication : matières consommées, main-d'œuvre, énergie, pertes, séchage, produits/rejetés, coût et rentabilité par lot. | F |
| RM-602 | Location : identification unitaire du matériel ; **double réservation interdite** sur une même période. | F |
| RM-603 | Location : contrat, caution, état des lieux sortie/retour, pénalités. | F |

## Validations et antifraude (cahier §10)

| ID | Règle | Statut |
|---|---|---|
| RM-701 | Moteur de validation configurable par société, type d'opération, montant et niveau de risque. | F |
| RM-702 | Au-delà des seuils paramétrés, **seul le PDG** valide. | AV (seuils) |
| RM-703 | MFA obligatoire pour les rôles à droits de validation ou financiers. | F |
| RM-704 | Le journal d'audit est en ajout seul (append-only), chaîné par hachage pour détecter toute altération. | F |
| RM-705 | Détections : écarts de caisse, remises abusives, paiements en double, fournisseurs suspects, fractionnement de dépenses, dépôts non rapprochés, mouvements anormaux, annulations, livraisons non prouvées. Alerte critique immédiate au PDG + registre d'enquête. | F |

## Livraison (cahier §11)

| ID | Règle | Statut |
|---|---|---|
| RM-801 | Workflow : commande → réservation → préparation → contrôle → chargement → départ → arrivée → déchargement → vérification → confirmation → clôture. | F |
| RM-802 | Validation automatique seulement si preuves (quantités, signature ou OTP, horodatage) complètes ; sinon litige et contrôle manuel. | F |
| RM-803 | Mode hors ligne du livreur : synchronisation idempotente (identifiant client unique par opération), sans doublon. | F |

## Documents (cahier §12)

| ID | Règle | Statut |
|---|---|---|
| RM-901 | Numérotation unique, continue, par société, type de document et exercice (ex. `KDM-FAC-2027-000123`). | AV (format) |
| RM-902 | Devis : date de validité, expiration automatique du statut, versionnage ; aucune suppression automatique des documents à conserver. | F |
