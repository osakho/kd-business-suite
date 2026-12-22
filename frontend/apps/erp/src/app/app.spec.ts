import { TestBed } from '@angular/core/testing';
import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Router, UrlTree, provideRouter } from '@angular/router';
import { PROFILS_DEMO, SessionService } from './core/auth/session.service';
import { exigerPermission } from './core/auth/permission.guard';
import { idempotenceInterceptor } from './core/api/idempotence.interceptor';
import { TraductionService } from './core/i18n/traduction.service';
import { profilDemoInterceptor } from './core/api/profil-demo.interceptor';
import { Article, regrouperStock } from './core/api/modeles';
import { menuPour } from './layout/menu';
import { operationsPour } from './pages/clients/operations';

const profil = (role: string) => PROFILS_DEMO.find((p) => p.role === role)!;

describe('Socle ERP (F-12)', () => {
  beforeEach(() => {
    localStorage.clear();
    sessionStorage.clear();
    TestBed.configureTestingModule({
      providers: [provideRouter([]), provideHttpClient(withInterceptors([idempotenceInterceptor, profilDemoInterceptor])), provideHttpClientTesting()],
    });
  });

  it('le menu suit les permissions : le caissier voit les ventes, pas les validations ni l’audit', () => {
    const session = TestBed.inject(SessionService);
    session.connecter(profil('CAIS'));
    const chemins = menuPour((p) => session.aLaPermission(p)).map((e) => e.chemin);
    expect(chemins).toContain('/ventes');
    expect(chemins).not.toContain('/validations');
    expect(chemins).not.toContain('/audit');
  });

  it("l'administrateur technique ne voit aucune entrée financière (RM-008)", () => {
    const session = TestBed.inject(SessionService);
    session.connecter(profil('ADM'));
    const chemins = menuPour((p) => session.aLaPermission(p)).map((e) => e.chemin);
    expect(chemins).not.toContain('/ventes');
    expect(chemins).not.toContain('/caisse');
    expect(chemins).not.toContain('/validations');
  });

  it('la garde redirige vers /interdit sans la permission et vers /connexion sans session', () => {
    const session = TestBed.inject(SessionService);
    const router = TestBed.inject(Router);
    const garde = exigerPermission('validations.decider');
    const executer = () => TestBed.runInInjectionContext(() => garde({} as never, {} as never)) as UrlTree | boolean;

    expect(router.serializeUrl(executer() as UrlTree)).toBe('/connexion');
    session.connecter(profil('CAIS'));
    expect(router.serializeUrl(executer() as UrlTree)).toBe('/interdit');
    session.connecter(profil('PDG'));
    expect(executer()).toBe(true);
  });

  it("l'arabe passe le document en RTL", () => {
    const i18n = TestBed.inject(TraductionService);
    i18n.changer('ar');
    TestBed.tick();
    expect(document.documentElement.dir).toBe('rtl');
    expect(i18n.t('menu.ventes')).toBe('المبيعات');
    i18n.changer('fr');
    TestBed.tick();
    expect(document.documentElement.dir).toBe('ltr');
  });

  it('chaque écriture porte une Idempotency-Key, pas les lectures (F-08)', () => {
    const http = TestBed.inject(HttpClient);
    const controle = TestBed.inject(HttpTestingController);
    http.get('/api/x').subscribe();
    http.post('/api/x', {}).subscribe();
    expect(controle.expectOne({ method: 'GET' }).request.headers.has('Idempotency-Key')).toBe(false);
    expect(controle.expectOne({ method: 'POST' }).request.headers.get('Idempotency-Key')).toMatch(/^[0-9a-f-]{36}$/);
  });

  it('le profil de démonstration est annoncé à notre API seulement', () => {
    TestBed.inject(SessionService).connecter(profil('MAG'));
    const http = TestBed.inject(HttpClient);
    const controle = TestBed.inject(HttpTestingController);
    http.get('/api/x').subscribe();
    http.get('https://exemple.test/x').subscribe();
    expect(controle.expectOne('/api/x').request.headers.get('X-Demo-Profil')).toBe('MAG');
    expect(controle.expectOne('https://exemple.test/x').request.headers.has('X-Demo-Profil')).toBe(false);
  });

  it("l'état du stock compare le total de tous les sites aux seuils de l'article", () => {
    const article = (id: string): Article => ({ id, sku: id, designation: id, uniteBase: 'PCE', seuilAlerte: 25, seuilCritique: 10, statut: 'Actif', prixEnVigueur: [] });
    const solde = (articleId: string, siteId: string, quantite: number) => ({ articleId, siteId, quantite, coutMoyenPondere: 2 });
    const lignes = regrouperStock([article('a'), article('b'), article('c')], [solde('a', 's1', 20), solde('a', 's2', 20), solde('b', 's1', 25), solde('c', 's1', 9)]);
    expect(lignes.map((l) => l.etat)).toEqual(['normal', 'alerte', 'critique']);
    expect(lignes[0].total).toBe(40);
    expect(lignes[0].valeur).toBe(80);
  });

  it('fiche client : chaque rôle ne voit que ses opérations, et on ne débloque que ce qui est bloqué', () => {
    const session = TestBed.inject(SessionService);
    const operations = (role: string, bloque: boolean) => {
      session.connecter(profil(role));
      return operationsPour((p) => session.aLaPermission(p), bloque);
    };
    expect(operations('VTE', false)).toEqual(['depot', 'remboursement', 'plafond', 'blocage']);
    expect(operations('VTE', true)).toEqual(['depot', 'remboursement', 'plafond']);
    expect(operations('CAIS', false)).toEqual(['depot']);
    expect(operations('PDG', false)).toEqual([]);
    expect(operations('PDG', true)).toEqual(['deblocage']);
  });
});
