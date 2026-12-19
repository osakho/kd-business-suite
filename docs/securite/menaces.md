# Analyse des menaces (première version)

Méthode : scénarios de fraude interne (le risque principal pour un ERP de commerce) + STRIDE pour la technique.
Chaque menace pointe vers une règle (`RM-xxx`) ou un mécanisme, et vers un test du §16 du cahier.

## 1. Fraude interne

| # | Scénario | Contre-mesure | Test |
|---|---|---|---|
| F1 | Caissier encaisse en espèces puis annule la vente | annulation validée + motif, alerte sur taux d'annulation par caissier (RM-302, RM-705) | annulation sans validation refusée |
| F2 | Remises excessives à des proches | plafond par rôle, validation au-delà, détection de motifs répétés | remise > plafond bloquée |
| F3 | Sortie de marchandise sans vente | stock = mouvements, inventaires surprise, double comptage (RM-101, RM-104) | modification directe de quantité impossible |
| F4 | Fournisseur fictif ou RIB modifié | création/modif fournisseur validée, séparation commande/réception/paiement (RM-203, RM-204) | même personne ne peut pas payer ce qu'elle a commandé |
| F5 | Dépôt bancaire compté comme vente | dépôt = transfert, référence unique, rapprochement relevé (RM-401) | dépôt bancaire doublé refusé |
| F6 | Double encaissement Bankily/Masrvi | clé d'idempotence + référence externe unique (RM-307) | double confirmation de paiement |
| F7 | Fractionnement de dépenses sous le seuil | détection somme par fournisseur/période | 3 charges de 90 000 en 1 jour → alerte |
| F8 | Modification après clôture | période verrouillée, régularisation tracée (RM-306) | écriture sur période clôturée refusée |
| F9 | Livraison déclarée sans preuve | validation auto seulement avec preuves (RM-802) | livraison partielle → litige |
| F10 | Admin IT qui se donne des droits | rôles financiers non attribuables sans PDG (RM-008) | test d'autorisation |
| F11 | Effacement de traces | audit append-only chaîné, droits SQL limités (RM-704) | altération détectée par la vérification de chaîne |

## 2. STRIDE technique

| Catégorie | Menace | Contre-mesure |
|---|---|---|
| Usurpation | vol de mot de passe | OIDC + MFA, verrouillage, sessions courtes pour rôles financiers |
| Altération | modification de requêtes / webhooks | HTTPS, signature des webhooks quand disponible, re-vérification du statut auprès du fournisseur |
| Répudiation | « ce n'est pas moi » | audit avec session, IP, corrélation, date serveur |
| Divulgation | accès inter-sociétés | filtre EF + Row-Level Security + tests d'accès inter-sociétés |
| Déni de service | coupure Internet en magasin | POS dégradé hors ligne (phase 3, à cadrer), mobile hors ligne, reprise idempotente |
| Élévation de privilèges | API sans contrôle d'autorisation | policy par endpoint obligatoire (test d'architecture : aucun endpoint sans `[Authorize(Policy=...)]`) |

## 3. Risques ouverts
- Fonctionnement des caisses en cas de coupure Internet prolongée : à décider (POS local avec synchronisation,
  ou caisse de secours papier + saisie différée tracée).
- Disponibilité des API officielles des paiements mobiles : inconnue, simulation en attendant.
