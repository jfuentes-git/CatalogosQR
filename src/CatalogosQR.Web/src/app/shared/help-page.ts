import { Component, Input, OnInit, computed, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { environment } from '../../environments/environment';
import { ApiService } from '../core/api.service';
import { AuthService } from '../core/auth.service';
import { PublicPlanSummary } from '../core/contracts';
import {
  HELP_ARTICLES,
  HelpArticle,
  HelpFaqItem,
  HelpModuleCode,
  hydrateHelpArticlesWithPlans,
  searchHelpArticles
} from './help-catalog';

@Component({
  selector: 'app-help-page',
  standalone: true,
  imports: [FormsModule, RouterLink],
  templateUrl: './help-page.html',
  styleUrl: './help-page.css',
})
export class HelpPage implements OnInit {
  @Input() mode = 'docs';

  readonly query = signal('');
  readonly selectedModuleId = signal<string>('all');
  readonly expandedArticleId = signal<string | null>(null);
  readonly loadingContext = signal(false);
  readonly plans = signal<PublicPlanSummary[]>([]);

  constructor(readonly api: ApiService, readonly auth: AuthService) {}

  async ngOnInit(): Promise<void> {
    this.api.publicPlans().then(list => this.plans.set(list)).catch(() => {});
    if (this.auth.isAuthenticated()) {
      this.loadingContext.set(true);
      try {
        await Promise.all([
          this.api.currentProfile() ? Promise.resolve(this.api.currentProfile()) : this.api.refreshProfile().catch(() => null),
          this.api.modulesLoaded() ? Promise.resolve(this.api.activeModules()) : this.api.refreshCurrentModules().catch(() => [])
        ]);
      } finally {
        this.loadingContext.set(false);
      }
    }
  }

  readonly isAuthenticated = computed(() => this.auth.isAuthenticated());
  readonly isOwner = computed(() => this.isAuthenticated() && this.api.isTenantOwner());

  readonly audienceLabel = computed(() => {
    if (!this.isAuthenticated()) return 'Guías públicas para visitantes y nuevos negocios';
    if (this.isOwner()) return 'Vista completa de Administrador (Propietario)';
    const roleName = this.api.currentProfile()?.roleName || 'Colaborador';
    return `Vista personalizada para tu rol: ${roleName}`;
  });

  readonly visibleArticles = computed<HelpArticle[]>(() => {
    const authed = this.isAuthenticated();
    const owner = this.isOwner();
    const hydrated = hydrateHelpArticlesWithPlans(HELP_ARTICLES, this.plans());

    return hydrated.filter(article => {
      if (article.audience === 'all') return true;

      if (!authed) {
        if (article.audience === 'public_and_owner') return true;
        return article.audience === 'module' && (article.requiredModule === 'CATALOGS' || article.requiredModule === 'ORDERS');
      }

      if (owner) return true;

      if (article.audience === 'owner' || article.audience === 'public_and_owner') {
        return false;
      }

      if (article.audience === 'module' && article.requiredModule) {
        return this.canMemberSeeModule(article.requiredModule);
      }

      return false;
    });
  });

  readonly searchOutcome = computed(() => searchHelpArticles(this.visibleArticles(), this.query()));

  readonly filteredBrowseArticles = computed<HelpArticle[]>(() => {
    const mod = this.selectedModuleId();
    const list = this.visibleArticles();
    return mod === 'all' ? list : list.filter(a => a.id === mod);
  });

  readonly visibleFaqs = computed<{ article: HelpArticle; faq: HelpFaqItem }[]>(() => {
    const outcome = this.searchOutcome();
    const source = outcome.kind === 'idle'
      ? this.visibleArticles()
      : outcome.results.map(r => r.article);

    return source.flatMap(article => article.faqs.map(faq => ({ article, faq })));
  });

  readonly quickSuggestions = computed<string[]>(() => {
    const ids = new Set(this.visibleArticles().map(a => a.id));
    const list: string[] = ['¿Cómo iniciar sesión?'];
    if (ids.has('catalogos-y-productos')) list.push('¿Cómo insertar un producto?');
    if (ids.has('pedidos-y-catalogo-publico')) list.push('¿Cómo funciona el mapa en pedidos?');
    if (ids.has('caja-y-tickets')) list.push('¿Cuándo puedo cobrar en Caja?');
    if (ids.has('inventario')) list.push('¿Cómo activar control de stock?');
    if (ids.has('equipo-y-roles')) list.push('¿Cómo invitar a un miembro?');
    return list.slice(0, 5);
  });

  readonly supportWhatsAppDigits = computed(() =>
    (environment.supportWhatsAppNumber || '').replace(/\D+/g, '')
  );

  readonly hasSupportWhatsApp = computed(() => this.supportWhatsAppDigits().length >= 8);

  readonly supportWhatsAppUrl = computed(() => {
    const digits = this.supportWhatsAppDigits();
    if (!digits) return '';
    const q = this.query().trim();
    const profile = this.api.currentProfile();
    const context = profile?.businessName
      ? ` (Negocio: ${profile.businessName}, Rol: ${profile.roleName || 'Usuario'})`
      : '';
    const text = q
      ? `Hola soporte técnico de CatálogosQR${context}. No encontré respuesta en el Centro de Ayuda para mi consulta: "${q}". ¿Me pueden apoyar?`
      : `Hola soporte técnico de CatálogosQR${context}. Necesito ayuda con la plataforma.`;
    return `https://wa.me/${digits}?text=${encodeURIComponent(text)}`;
  });

  applySuggestion(text: string): void {
    this.query.set(text);
    this.selectedModuleId.set('all');
  }

  clearSearch(): void {
    this.query.set('');
  }

  selectModule(id: string): void {
    this.selectedModuleId.set(id);
    if (id !== 'all') {
      this.expandedArticleId.set(id);
    }
  }

  toggleArticle(id: string): void {
    this.expandedArticleId.update(curr => (curr === id ? null : id));
  }

  isExpanded(id: string): boolean {
    const expanded = this.expandedArticleId();
    if (expanded === id) return true;
    const outcome = this.searchOutcome();
    if (outcome.kind !== 'idle' && outcome.results.length === 1 && outcome.results[0].article.id === id) {
      return true;
    }
    return this.filteredBrowseArticles().length === 1 && this.filteredBrowseArticles()[0].id === id;
  }

  backDestination(): string {
    return this.isAuthenticated() ? '/app' : '/';
  }

  backLabel(): string {
    return this.isAuthenticated() ? '← Volver al panel' : '← Inicio';
  }

  private canMemberSeeModule(code: HelpModuleCode): boolean {
    return this.api.hasModule(code);
  }
}
