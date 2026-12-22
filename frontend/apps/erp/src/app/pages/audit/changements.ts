import { LigneJournal } from '../../core/api/modeles';

export interface Changement { champ: string; avant: unknown; apres: unknown; }

/** Une ligne par champ : la valeur avant et après. Les champs vides des deux côtés n'apprennent rien. */
export function changements(ligne: LigneJournal): Changement[] {
  const avant = ligne.anciennesValeurs ?? {};
  const apres = ligne.nouvellesValeurs ?? {};
  return [...new Set([...Object.keys(avant), ...Object.keys(apres)])]
    .map((champ) => ({ champ, avant: avant[champ] ?? null, apres: apres[champ] ?? null }))
    .filter((c) => c.avant !== null || c.apres !== null);
}

/** « MouvementProvision » devient « Mouvement provision » ; le préfixe du module et les suffixes techniques (Id, Utc) sont retirés. */
export function lisible(nom: string): string {
  const mots = nom.slice(nom.lastIndexOf('.') + 1).replace(/([a-zà-ÿ0-9])([A-Z])/g, '$1 $2').toLowerCase().replace(/ (id|utc)$/, '');
  return mots.charAt(0).toUpperCase() + mots.slice(1);
}
