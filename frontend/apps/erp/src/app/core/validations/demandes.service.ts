import { httpResource } from '@angular/common/http';
import { Injectable, computed, inject } from '@angular/core';
import { BonCommande, Client, DemandeRemboursement, Fournisseur } from '../api/modeles';
import { Permissions } from '../auth/permissions';
import { SocieteService } from '../societe/societe.service';
import { regrouperDemandes } from './demandes';

/** Demandes en attente de la société active. Fourni par chaque écran : les données sont relues à l'ouverture. */
@Injectable()
export class DemandesService {
  private readonly societe = inject(SocieteService);

  readonly bons = httpResource<BonCommande[]>(() => this.societe.url('achats', 'bons-commande', Permissions.achatsLire));
  readonly fournisseurs = httpResource<Fournisseur[]>(() => this.societe.url('achats', 'fournisseurs', Permissions.achatsLire));
  readonly clients = httpResource<Client[]>(() => this.societe.url('ventes', 'clients', Permissions.clientsLire));
  readonly remboursements = httpResource<DemandeRemboursement[]>(() => this.societe.url('ventes', 'remboursements-provision?statut=EnAttente', Permissions.provisionsLire));

  private readonly sources = [this.bons, this.fournisseurs, this.clients, this.remboursements];
  readonly chargement = computed(() => this.sources.some((s) => s.isLoading()));
  readonly erreur = computed(() => this.sources.map((s) => s.error()).find((e) => e !== undefined));
  readonly liste = computed(() =>
    regrouperDemandes({
      remboursements: this.remboursements.hasValue() ? this.remboursements.value() : [],
      clients: this.clients.hasValue() ? this.clients.value() : [],
      bons: this.bons.hasValue() ? this.bons.value() : [],
      fournisseurs: this.fournisseurs.hasValue() ? this.fournisseurs.value() : [],
    }),
  );

  recharger(): void {
    for (const source of this.sources) source.reload();
  }
}
