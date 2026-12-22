import { Routes } from '@angular/router';
import { Permissions } from './core/auth/permissions';
import { exigerConnexion, exigerPermission } from './core/auth/permission.guard';
import { Shell } from './layout/shell';

export const routes: Routes = [
  { path: 'connexion', loadComponent: () => import('./pages/connexion/connexion').then((m) => m.Connexion) },
  {
    path: '',
    component: Shell,
    canActivate: [exigerConnexion],
    children: [
      { path: '', pathMatch: 'full', redirectTo: 'tableau-bord' },
      {
        path: 'tableau-bord',
        canActivate: [exigerPermission(Permissions.organisationLire)],
        loadComponent: () => import('./pages/tableau-bord/tableau-bord').then((m) => m.TableauBord),
      },
      {
        path: 'organisation',
        canActivate: [exigerPermission(Permissions.organisationLire)],
        loadComponent: () => import('./pages/organisation/organisation').then((m) => m.Organisation),
      },
      {
        path: 'articles',
        canActivate: [exigerPermission(Permissions.catalogueLire)],
        loadComponent: () => import('./pages/articles/articles').then((m) => m.Articles),
      },
      {
        path: 'stocks',
        canActivate: [exigerPermission(Permissions.stocksLire)],
        loadComponent: () => import('./pages/stocks/stocks').then((m) => m.Stocks),
      },
      {
        path: 'achats',
        canActivate: [exigerPermission(Permissions.achatsLire)],
        loadComponent: () => import('./pages/achats/achats').then((m) => m.Achats),
      },
      {
        path: 'clients',
        canActivate: [exigerPermission(Permissions.clientsLire)],
        loadComponent: () => import('./pages/clients/clients').then((m) => m.Clients),
      },
      {
        path: 'validations',
        canActivate: [exigerPermission(Permissions.validationsDecider)],
        loadComponent: () => import('./pages/validations/validations').then((m) => m.Validations),
      },
      {
        path: 'audit',
        canActivate: [exigerPermission(Permissions.auditLire)],
        loadComponent: () => import('./pages/audit/audit').then((m) => m.Audit),
      },
      { path: 'interdit', loadComponent: () => import('./pages/interdit/interdit').then((m) => m.Interdit) },
      { path: '**', redirectTo: 'tableau-bord' },
    ],
  },
];
