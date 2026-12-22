# Modèle de données — KD Business Suite (phase 1)

Modèle **logique** des phases 2 à 4 (cœur : où sont la marchandise et l'argent). Les modules des phases 5–7
(briqueterie, location, logistique, RH) sont esquissés en fin de document et seront détaillés dans leur phase.
Le schéma physique final sortira des migrations EF Core (phase 2).

## 1. Conventions

| Sujet | Convention |
|---|---|
| Schémas | un par module : `identity`, `org`, `catalog`, `inventory`, `procurement`, `sales`, `payments`, `treasury`, `accounting`, `approvals`, `audit`, `config`, ... |
| Clés primaires | `Id uniqueidentifier` généré côté application en **GUID v7** (ordonné dans le temps → index peu fragmentés, génération hors ligne possible sur mobile). |
| Multi-société | colonne `SocieteId` **non nulle** sur toute table métier + index en tête ; Row-Level Security. |
| Montants | `decimal(19,4)` + `Devise char(3)` (MRU par défaut). Quantités : `decimal(18,4)`. |
| Dates | `datetime2(3)` en UTC, suffixe `Utc` (ex. `CreeLeUtc`). Date métier de journée : `date` (journée de caisse). |
| Concurrence | `Version rowversion` sur les agrégats modifiables. |
| Traçabilité | `CreeLeUtc`, `CreeParId`, `ModifieLeUtc`, `ModifieParId` + journal `audit.JournalAudit`. |
| Suppression | jamais physique sur les données métier : statut (`Annule`, `Archive`) ; tables registre en ajout seul. |
| Numéros de document | `config.SequenceDocument` (société, type, exercice) + contrainte d'unicité sur le numéro. |
| Énumérations | stockées en `varchar` lisible (`'EnAttenteValidation'`), contrôlées par `CHECK`. |

## 2. Organisation et identité

```mermaid
erDiagram
  GROUPE ||--o{ SOCIETE : contient
  SOCIETE ||--o{ SITE : "magasin / dépôt / usine"
  SITE ||--o{ EMPLACEMENT : contient
  SITE ||--o{ CAISSE : possede
  UTILISATEUR ||--o{ AFFECTATION : a
  ROLE ||--o{ AFFECTATION : "attribué via"
  SOCIETE ||--o{ AFFECTATION : "dans"
  ROLE ||--o{ ROLE_PERMISSION : regroupe
  PERMISSION ||--o{ ROLE_PERMISSION : ""
```

| Table | Colonnes clés |
|---|---|
| `org.Societe` | Id, Code (`KDM`, `KDB`), RaisonSociale, NIF, DeviseParDefaut, Fuseau, Actif |
| `org.Site` | Id, SocieteId, Type (`Magasin`,`Depot`,`Usine`,`PointVente`), Nom, Adresse |
| `org.Emplacement` | Id, SiteId, Code (allée/rayon), Libelle |
| `org.Caisse` | Id, SocieteId, SiteId, Code, Actif |
| `identity.Utilisateur` | Id, Login, NomComplet, Telephone, MfaActif, Statut |
| `identity.Role` | Id, Code (`PDG`, `CAISSIER`...), EstFinancier, EstTechnique |
| `identity.Permission` | Id, Code (`ventes.annuler`), Ressource, Action |
| `identity.Affectation` | UtilisateurId, RoleId, SocieteId, SiteId (nullable), DebutUtc, FinUtc |

Contrainte : un `Role.EstTechnique = 1` ne peut recevoir aucune `Permission` d'une ressource financière (RM-008).

## 3. Catalogue et stocks

```mermaid
erDiagram
  CATEGORIE ||--o{ ARTICLE : classe
  UNITE ||--o{ ARTICLE : "unité de base"
  ARTICLE ||--o{ CONVERSION_UNITE : "se convertit"
  ARTICLE ||--o{ PRIX_ARTICLE : "historique prix"
  ARTICLE ||--o{ MOUVEMENT_STOCK : ""
  EMPLACEMENT ||--o{ MOUVEMENT_STOCK : ""
  ARTICLE ||--o{ SOLDE_STOCK : ""
  INVENTAIRE ||--o{ LIGNE_INVENTAIRE : ""
```

| Table | Colonnes clés |
|---|---|
| `catalog.Categorie` | Id, SocieteId, ParentId, Libelle (quincaillerie, ciment, fers, tôles, bois, peinture, plomberie, électricité, ameublement, outils) |
| `catalog.Unite` | Id, Code (`PCE`,`SAC`,`KG`,`T`,`M`,`M2`,`M3`,`L`,`CTN`,`PAL`), Libelle |
| `catalog.Article` | Id, SocieteId, Sku (unique/société), CodeBarres, CategorieId, UniteBaseId, Caracteristiques (json : diamètre, épaisseur...), FournisseurPrincipalId, SeuilAlerte, SeuilCritique, TauxTaxe, Statut, Version |
| `catalog.ConversionUnite` | ArticleId, UniteId, FacteurVersBase `decimal(18,6)` (ex. 1 T = 1000 KG ; 1 barre Ø12 = 10,66 KG) |
| `catalog.PrixArticle` | Id, ArticleId, Type (`AchatRef`,`VenteDetail`,`VenteGros`,`VentePro`), Montant, DebutUtc, FinUtc, ValideParId |
| `inventory.MouvementStock` | Id, SocieteId, ArticleId, EmplacementId, Type (cf. RM-102), Quantite (signée, unité de base), CoutUnitaire, DocumentType, DocumentId, Motif, ActeurId, DateUtc, MouvementLieId (transferts), CorrelationId |
| `inventory.SoldeStock` | SocieteId, ArticleId, EmplacementId, Quantite, CoutMoyenPondere, Version — **projection** ; `CHECK (Quantite >= 0)` sauf paramètre société |
| `inventory.Inventaire` | Id, SocieteId, SiteId, Type (`Tournant`,`Surprise`,`Annuel`), Statut, OuvertParId, ValideParId |
| `inventory.LigneInventaire` | InventaireId, ArticleId, EmplacementId, QteTheorique, Comptage1, Comptage1ParId, Comptage2, Comptage2ParId, Ecart, MouvementAjustementId |

Valorisation : **coût moyen pondéré** (CMP, D7). Lot 1 de la phase 3 : CMP tenu **par article et par site** sur
`SoldeStock` (un transfert transporte le coût du site d'origine) ; choix confirmé le 22/12/2026 (D13).

Implémentation lot 1 (phase 3) : `MouvementStock` et `SoldeStock` portent `SiteId` (le lieu de stockage) en attendant
les emplacements fins (`EmplacementId`, avec les inventaires V-04). `MouvementStock.SoldeApres` garde le solde après
chaque mouvement pour expliquer l'historique. Contrepassation = `Type = 'Contrepassation'` + `MouvementLieId`, unique
par mouvement (index filtré). Trigger `TR_MouvementStock_AjoutSeul` : `UPDATE`/`DELETE` refusés par la base.

## 4. Achats et fournisseurs

| Table | Colonnes clés |
|---|---|
| `procurement.Fournisseur` | Id, SocieteId, Code, RaisonSociale, NIF, Telephone, CoordonneesBancaires (chiffré), Statut, ValideParId |
| `procurement.DemandeAchat` (+ lignes) | Id, SocieteId, DemandeurId, Motif, Statut |
| `procurement.BonCommande` (+ lignes) | Id, Numero, FournisseurId, Devise, TauxChange, Statut, CreeParId, ValideParId |
| `procurement.Reception` (+ lignes) | Id, Numero, BonCommandeId, SiteId, RecuParId, DateUtc — génère `MouvementStock` |
| `procurement.FactureFournisseur` (+ lignes) | Id, NumeroFournisseur, FournisseurId, MontantTTC, Echeance, StatutRapprochement (3 voies), AutoriseParId |
| `procurement.PaiementFournisseur` | Id, FactureId, Montant, Moyen, CompteTresorerieId, PayeParId |

Contrainte applicative RM-203 : `BonCommande.CreeParId`, `Reception.RecuParId`, `FactureFournisseur.AutoriseParId`
tous différents.

Implémentation lot 2 (phase 3) : `Fournisseur` (statut `EnAttenteValidation` à la création et à chaque changement de
RIB, `SoumisParId` ≠ `ValideParId`), `BonCommande` + `LigneBonCommande` (`QuantiteRecue` ≤ `Quantite` par contrainte
`CHECK`, `rowversion`, `NombreFactures` pour sérialiser la facturation), `Reception` + `LigneReception` (coût = prix du
BC), `FactureFournisseur` + `LigneFacture` (unique par fournisseur et numéro, statut `Rapprochee` / `EnEcart` /
`PaiementAutorise`, écarts en texte). Quantités en unité de base, prix en devise de la société. La réception publie
`ReceptionEnregistreeIntegration` ; le module Stock crée les `EntreeAchat` (index unique `UX_MouvementStock_Source`
contre le rejeu). Demande d'achat, consultation et `PaiementFournisseur` : lots ultérieurs / phase 4.

## 5. Ventes, clients, provisions, paiements

```mermaid
erDiagram
  CLIENT ||--o{ VENTE : ""
  CLIENT ||--o{ MOUVEMENT_PROVISION : ""
  CLIENT ||--o{ ECHEANCE_CREDIT : ""
  VENTE ||--|{ LIGNE_VENTE : ""
  VENTE ||--o{ ENCAISSEMENT : "réglée par"
  SESSION_CAISSE ||--o{ ENCAISSEMENT : ""
  CAISSE ||--o{ SESSION_CAISSE : ""
  DEVIS ||--o| VENTE : "transformé en"
```

| Table | Colonnes clés |
|---|---|
| `sales.Client` | Id, SocieteId, Code, Nom, Telephone, Type (`Particulier`,`Pro`,`Revendeur`), PlafondCredit, Bloque, Version |
| `sales.Devis` (+ lignes) | Id, Numero, VersionDevis, ClientId, ValideJusquau, Statut (`Brouillon`,`Envoye`,`Accepte`,`Expire`,`Remplace`) |
| `sales.Vente` | Id, Numero, SocieteId, SiteId, SessionCaisseId, ClientId (nullable), Canal (`Comptoir`,`Boutique`,`Mobile`), Type (`Detail`,`Gros`), TotalHT, TotalTaxe, TotalTTC, RemiseTotale, Statut (`Brouillon`,`EnAttenteValidation`,`Validee`,`Annulee`), VendeurId, Version |
| `sales.LigneVente` | VenteId, ArticleId, Quantite, UniteId, QuantiteBase, PrixUnitaire, Remise, CoutUnitaire (figé à la vente → marge) |
| `sales.Retour` / `sales.Avoir` | référence la vente d'origine ; jamais de modification de la vente |
| `sales.MouvementProvision` | Id, SocieteId, ClientId, Type (`Depot`,`Consommation`,`Remboursement`), Montant (signé), VenteId, EncaissementId, Motif, ActeurId, DateUtc |
| `sales.SoldeProvision` | ClientId, Solde, Version — projection ; `CHECK (Solde >= 0)` (RM-503) |
| `sales.EcheanceCredit` | Id, ClientId, VenteId, Montant, Echeance, MontantRegle, Statut |
| `payments.Encaissement` | Id, SocieteId, SessionCaisseId, Moyen (`Especes`,`Bankily`,`Masrvi`,`Seddad`,`BIMBANK`,`Virement`,`Provision`,`Credit`), Montant, ReferenceExterne, CleIdempotence (**unique**), Statut (`EnAttente`,`Confirme`,`Echoue`,`Rembourse`) |
| `payments.NotificationPasserelle` | Id, Fournisseur, ReferenceExterne (unique par fournisseur), PayloadBrut, SignatureValide, RecueLeUtc, TraiteeLeUtc |

Exemple RM-502 dans `MouvementProvision` : +20 000, +30 000, +50 000, −65 000 → `SoldeProvision` = 35 000 MRU.

Implémentation lot 3 (phase 3) : `sales.Client` porte en plus `PlafondPropose` / `PlafondProposeParId` (une hausse de
plafond n'est en vigueur qu'après validation par une autre personne ; une baisse est immédiate), `MotifBlocage`,
`BloqueParId`. `sales.DerogationCredit` (Montant, Statut `EnAttente`/`Accordee`/`Refusee`/`Utilisee`, `ExpireLeUtc`,
`UtiliseePar`) porte la validation exceptionnelle PDG de RM-501. `sales.MouvementProvision` a une colonne `SoldeApres`,
un `CHECK` qui lie le signe au type et un index unique `(SocieteId, DocumentType, DocumentReference)` sur les
consommations et remboursements (une vente ne consomme qu'une fois). `sales.DemandeRemboursementProvision`
(Montant, `ExigePdg` figé à la demande, Statut, `MouvementId`) trace RM-504. `sales.EcheanceCredit` viendra avec les
ventes à crédit (V-09). RLS sur les 5 tables, trigger ajout seul sur `MouvementProvision`.

Implémentation lot 4 (phase 3) : `payments.Encaissement` (Numero `KDM-ENC-…`, Moyen limité à l'argent réellement reçu :
`Especes`, `Bankily`, `Masrvi`, `Seddad`, `BIMBANK`, `Virement` — provision et crédit restent dans `sales`), `Source`
(`Comptant`, `Webhook`, `Interrogation`), `rowversion` ; index unique `(Moyen, ReferenceExterne)`. La clé
d'idempotence HTTP est dans `config.RequeteIdempotente` (F-08), pas dans la table. `payments.NotificationPasserelle`
est en ajout seul (trigger) ; l'unicité `(Fournisseur, IdNotification)` ne porte que sur les signatures valides.

Implémentation lot 5 (phase 3) : `sales.Vente` sans `SessionCaisseId` ni `Canal` tant que les sessions de caisse
n'existent pas (phase 4) ; `RemisePourcent`, `MontantBrutHT`, `RemiseExigePdg` (figé à la création), `RemiseValideeParId`,
`FinaliseeParId`, `MotifAnnulation`, `CHECK` sur la cohérence des totaux. `sales.LigneVente` porte `PrixUnitaire` (par
unité de base, lu au catalogue), `TauxTaxe`, montants arrondis par ligne et `CoutUnitaire` figé à la sortie de stock.
`sales.ReglementVente` (Moyen, Montant, EncaissementId unique) : espèces et mobile exigent un encaissement confirmé,
provision et crédit n'en ont pas (`CHECK`). `sales.EcheanceCredit` (échéance D2), `Client.NombreVentesCredit` sérialise
les ventes à crédit concurrentes. Côté stock, `UX_MouvementStock_Source` couvre aussi `DocumentType = 'Vente'`.

## 6. Trésorerie, clôtures et comptabilité

| Table | Colonnes clés |
|---|---|
| `treasury.SessionCaisse` | Id, CaisseId, JourneeCaisse `date`, CaissierId, OuverteLeUtc, FermeeLeUtc, Statut (`Ouverte`,`EnCloture`,`Cloturee`,`Validee`) |
| `treasury.ClotureCaisse` | Id, SessionCaisseId, ValideParId, Statut |
| `treasury.LigneCloture` | ClotureId, Moyen, MontantTheorique, MontantCompte, Ecart, Justification |
| `treasury.ClotureHebdo` | Id, SocieteId, SemaineDebut, SemaineFin, Indicateurs (json figé), ValideParId |
| `treasury.CompteTresorerie` | Id, SocieteId, Type (`Caisse`,`Banque`,`Mobile`), Libelle, Iban/Numero (chiffré), Devise |
| `treasury.MouvementTresorerie` | Id, CompteId, Type, Montant (signé), DocumentType, DocumentId, ActeurId, DateUtc, StatutRapprochement |
| `treasury.Depot` | Id, Reference (unique), CompteSourceId, CompteDestinationId, Montant, Justificatif, Statut, LigneReleveId — **transfert** (RM-401) |
| `treasury.LigneReleve` | Id, CompteId, DateOperation, Libelle, Montant, ReferenceBanque, RapprocheAvec |
| `accounting.Exercice` / `accounting.Periode` | Id, SocieteId, Debut, Fin, Statut (`Ouverte`,`Cloturee`) |
| `accounting.CompteComptable` | Id, SocieteId, Numero, Libelle, Classe — plan à valider avec l'expert-comptable (cf. décision D5) |
| `accounting.Journal` | Id, SocieteId, Code (`VT`,`AC`,`CA`,`BQ`,`OD`) |
| `accounting.Ecriture` | Id, JournalId, PeriodeId, Numero, DateComptable, Libelle, Source (DocumentType/Id), EcritureContrepasseeId |
| `accounting.LigneEcriture` | EcritureId, CompteId, Debit, Credit, TiersId — contrainte : somme Débit = somme Crédit par écriture |

## 7. Validation, audit, configuration

| Table | Colonnes clés |
|---|---|
| `approvals.RegleValidation` | Id, SocieteId, TypeOperation, MontantMin, MontantMax, NiveauRisque, CircuitJson (rôles successifs), Actif, Version |
| `approvals.DemandeValidation` | Id, SocieteId, TypeOperation, OperationId, Montant, DemandeurId, Statut, CreeLeUtc |
| `approvals.DecisionValidation` | DemandeId, Niveau, ValidateurId, Decision, Motif, DateUtc, SessionId |
| `audit.JournalAudit` | Id `bigint identity`, SocieteId, DateServeurUtc, UtilisateurId, SessionId, CorrelationId, Action, Entite, EntiteId, AnciennesValeurs (json), NouvellesValeurs (json), Motif, AdresseIp, HashPrecedent, Hash |
| `audit.Alerte` | Id, SocieteId, Type (écart caisse, remise abusive...), Gravite, Source, Statut, DestinatairesJson |
| `audit.DossierEnquete` | Id, AlerteId, OuvertParId, Statut, Conclusions |
| `config.Parametre` | SocieteId, Cle, Valeur, ModifieParId — chaque modification auditée |
| `config.SequenceDocument` | SocieteId, TypeDocument, Exercice, Prochain |
| `config.RequeteIdempotente` | Cle, UtilisateurId, Empreinte, ReponseStatut, ReponseCorps, ExpireLeUtc |
| `config.TauxChange` | Devise, DateEffet, Taux, SaisiParId |

## 8. Esquisse des modules des phases 5–7

- **Brickworks** : `OrdreFabrication` (formule, lot), `ConsommationMatiere` (→ MouvementStock), `CoutLot`
  (main-d'œuvre, énergie), `ResultatLot` (produits, rejetés, séchage).
- **Rentals** : `MaterielLocation` (n° de série unique), `Reservation` (contrainte d'exclusion de chevauchement
  par matériel), `ContratLocation`, `Caution`, `EtatDesLieux`.
- **Logistics** : `Livraison`, `EtapeLivraison` (workflow RM-801), `PreuveLivraison` (quantités, signature/OTP,
  photo, GPS), `Litige`.
- **HR / Assets** : `Employe`, `Contrat`, `Presence`, `Paie`, `Immobilisation`, `Amortissement`.

## 9. Index et intégrité prioritaires

- `MouvementStock (SocieteId, ArticleId, EmplacementId, DateUtc)` inclus `Quantite`.
- `Encaissement (CleIdempotence)` unique ; `NotificationPasserelle (Fournisseur, ReferenceExterne)` unique.
- `Depot (Reference)` unique → empêche le dépôt bancaire doublé.
- `Vente (SocieteId, Numero)` unique ; idem pour chaque type de document.
- Contrôle de chevauchement des réservations de location (trigger ou verrou applicatif + test).
