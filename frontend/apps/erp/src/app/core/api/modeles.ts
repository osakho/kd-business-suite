/** Formes renvoyées par l'API (sous-ensemble affiché). À remplacer par le client généré depuis OpenAPI (F-12). */
export interface Societe { id: string; code: string; raisonSociale: string; deviseParDefaut: string; }
export interface Site { id: string; type: string; nom: string; adresse: string | null; actif: boolean; }
export interface Prix { type: string; valeur: number; devise: string; }
export interface Article {
  id: string; sku: string; designation: string; uniteBase: string;
  seuilAlerte: number | null; seuilCritique: number | null; statut: string; prixEnVigueur: Prix[];
}
export interface Solde { articleId: string; siteId: string; quantite: number; coutMoyenPondere: number; }
export interface Mouvement {
  id: string; siteId: string; type: string; quantite: number; soldeApres: number; motif: string;
  documentReference: string | null; documentType: string | null; acteurId: string; dateUtc: string;
}
export interface LigneBonCommande { id: string; designation: string; quantite: number; quantiteRecue: number; }
export interface BonCommande { id: string; numero: string; fournisseurId: string; devise: string; total: number; statut: string; creeParId: string; lignes: LigneBonCommande[]; }
export interface Fournisseur { id: string; code: string; raisonSociale: string; statut: string; creeParId: string; }

export interface Client {
  id: string; code: string; nom: string; telephone: string | null; type: string; devise: string;
  plafondCredit: number; plafondPropose: number | null; plafondProposeParId: string | null; bloque: boolean; motifBlocage: string | null;
}
export interface MouvementProvision {
  id: string; type: string; montant: number; soldeApres: number; documentType: string | null; documentReference: string | null;
  motif: string; acteurId: string; dateUtc: string;
}
export interface Provision { solde: number; devise: string; mouvements: MouvementProvision[]; }
export interface DemandeRemboursement {
  id: string; clientId: string; montant: number; devise: string; motif: string; exigePdg: boolean; statut: string; demandeParId: string; motifRefus: string | null;
}
export interface ControleCredit { accorde: boolean; encours: number; message: string; }

export interface LigneJournal {
  numero: number; dateUtc: string; utilisateurId: string | null; correlationId: string; action: string; entite: string; entiteId: string; motif: string | null;
  anciennesValeurs: Record<string, unknown> | null; nouvellesValeurs: Record<string, unknown> | null;
}
export interface PageJournal { lignes: LigneJournal[]; valeursVisibles: boolean; suivant: number | null; }
export interface VerificationAudit { estIntegre: boolean; lignesVerifiees: number; detail: string | null; }

export type EtatStock = 'normal' | 'alerte' | 'critique';

export interface LigneStock { article: Article; parSite: Map<string, number>; total: number; valeur: number; etat: EtatStock; }

/** Une ligne par article : quantité par site, total de la société comparé aux seuils. Valeur indicative, pour affichage seulement. */
export function regrouperStock(articles: Article[], soldes: Solde[]): LigneStock[] {
  return articles.map((article) => {
    const lignes = soldes.filter((s) => s.articleId === article.id);
    const total = lignes.reduce((t, s) => t + s.quantite, 0);
    return {
      article,
      parSite: new Map(lignes.map((s) => [s.siteId, s.quantite])),
      total,
      valeur: lignes.reduce((t, s) => t + s.quantite * s.coutMoyenPondere, 0),
      etat: etatStock(article, total),
    };
  });
}

export function etatStock(article: Article, total: number): EtatStock {
  if (article.seuilCritique !== null && total <= article.seuilCritique) return 'critique';
  if (article.seuilAlerte !== null && total <= article.seuilAlerte) return 'alerte';
  return 'normal';
}

export const COULEUR_ETAT: Record<EtatStock, string> = { normal: 'vert', alerte: 'orange', critique: 'rouge' };

export const COULEUR_STATUT: Record<string, string> = {
  EnAttenteValidation: 'orange', Valide: 'bleu', PartiellementRecu: 'bleu', Recu: 'vert', Actif: 'vert', Annule: 'rouge', Suspendu: 'rouge',
  EnAttente: 'orange', Validee: 'vert', Refusee: 'rouge',
};
