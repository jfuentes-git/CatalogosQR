import { Component, DestroyRef, Input, OnInit, computed, effect, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { Meta, Title } from '@angular/platform-browser';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { environment } from '../../environments/environment';
import { ApiService } from '../core/api.service';
import { AuthService } from '../core/auth.service';
import { HelpAccessProfile, PublicPlanSummary, SubscriptionSummary } from '../core/contracts';
import {
  HELP_ARTICLES,
  HelpArticle,
  HelpFaqItem,
  HelpModuleCode,
  filterVisibleHelpArticles,
  hydrateHelpArticlesWithPlans,
  mapAdminArticlePayload,
  searchHelpArticles
} from './help-catalog';

export interface HelpFaqCategoryGroup {
  article: HelpArticle;
  faqs: HelpFaqItem[];
}

@Component({
  selector: 'app-help-page',
  standalone: true,
  imports: [FormsModule, RouterLink],
  templateUrl: './help-page.html',
  styleUrl: './help-page.css',
})
export class HelpPage implements OnInit {
  private readonly destroyRef = inject(DestroyRef);

  @Input() mode = 'docs';

  readonly query = signal('');
  readonly selectedModuleId = signal<string>('all');
  readonly selectedFaqCategory = signal<string>('all');
  readonly expandedArticleId = signal<string | null>(null);
  readonly requestedArticleId = signal<string | null>(null);
  readonly loadingContext = signal(false);
  readonly contextError = signal('');
  readonly plans = signal<PublicPlanSummary[]>([]);
  readonly accessProfile = signal<HelpAccessProfile | null>(null);
  readonly currentSubscription = signal<SubscriptionSummary | null>(null);

  constructor(
    readonly api: ApiService,
    readonly auth: AuthService,
    private readonly route: ActivatedRoute,
    private readonly router: Router,
    private readonly titleService: Title,
    private readonly metaService: Meta
  ) {
    effect(() => {
      this.updateSeoMetadata();
    });
  }

  async ngOnInit(): Promise<void> {
    this.route.paramMap.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(params => {
      const slug = params.get('articleId')?.trim().toLowerCase() || null;
      this.requestedArticleId.set(slug);
      if (slug) {
        this.selectedModuleId.set(slug);
        this.expandedArticleId.set(slug);
      } else {
        this.selectedModuleId.set('all');
      }
    });

    this.api.publicPlans().then(list => this.plans.set(list)).catch(() => {});

    this.loadingContext.set(true);
    try {
      const tasks: Promise<unknown>[] = [
        this.api.helpAccess()
          .then(profile => this.accessProfile.set(profile))
          .catch(() => this.accessProfile.set(null))
      ];

      if (this.auth.isAuthenticated()) {
        tasks.push(
          this.api.currentProfile() ? Promise.resolve(this.api.currentProfile()) : this.api.refreshProfile().catch(() => null),
          this.api.modulesLoaded() ? Promise.resolve(this.api.activeModules()) : this.api.refreshCurrentModules().catch(() => []),
          this.api.currentSubscription().then(sub => this.currentSubscription.set(sub)).catch(() => null)
        );
      }

      await Promise.all(tasks);
    } catch {
      this.contextError.set('No fue posible validar todos los permisos del Centro de Ayuda. Se muestran las guías disponibles.');
    } finally {
      this.loadingContext.set(false);
    }
  }

  readonly isAuthenticated = computed(() => this.auth.isAuthenticated());
  readonly isOwner = computed(() => this.isAuthenticated() && this.api.isTenantOwner());
  readonly isPlatformAdmin = computed(() =>
    this.isAuthenticated() && Boolean(this.api.currentProfile()?.isPlatformAdmin || this.accessProfile()?.isPlatformAdmin)
  );

  readonly audienceLabel = computed(() => {
    if (!this.isAuthenticated()) return 'Documentación pública';
    if (this.isPlatformAdmin()) return 'Superadministrador · Acceso completo';
    if (this.isOwner()) return 'Vista de Administrador (Propietario)';
    const roleName = this.api.currentProfile()?.roleName || 'Colaborador';
    return `Vista para tu rol: ${roleName}`;
  });

  readonly allKnownArticles = computed<HelpArticle[]>(() => {
    const hydrated = hydrateHelpArticlesWithPlans(HELP_ARTICLES, this.plans());
    const adminFromServer = (this.accessProfile()?.adminArticles ?? []).map(mapAdminArticlePayload);
    return [...hydrated, ...adminFromServer];
  });

  readonly visibleArticles = computed<HelpArticle[]>(() => {
    const serverIds = this.accessProfile()?.allowedArticleIds;
    const allowedSet = serverIds && serverIds.length ? new Set(serverIds) : null;

    return filterVisibleHelpArticles(this.allKnownArticles(), {
      isAuthenticated: this.isAuthenticated(),
      isOwner: this.isOwner(),
      isPlatformAdmin: this.isPlatformAdmin(),
      hasModule: (code: HelpModuleCode) => this.api.hasModule(code),
      serverAllowedIds: allowedSet
    });
  });

  readonly directArticleStatus = computed<'none' | 'allowed' | 'restricted' | 'not_found'>(() => {
    const requested = this.requestedArticleId();
    if (!requested || this.loadingContext()) return 'none';

    const visibleMatch = this.visibleArticles().find(a => a.id === requested);
    if (visibleMatch) return 'allowed';

    const knownLocally = HELP_ARTICLES.some(a => a.id === requested) || requested === 'administracion-plataforma';
    return knownLocally ? 'restricted' : 'not_found';
  });

  readonly activeDirectArticle = computed<HelpArticle | null>(() => {
    const requested = this.requestedArticleId();
    if (!requested) return null;
    return this.visibleArticles().find(a => a.id === requested) ?? null;
  });

  readonly searchOutcome = computed(() => searchHelpArticles(this.visibleArticles(), this.query()));

  readonly filteredBrowseArticles = computed<HelpArticle[]>(() => {
    const mod = this.selectedModuleId();
    const list = this.visibleArticles();
    return mod === 'all' ? list : list.filter(a => a.id === mod);
  });

  readonly faqCategoryGroups = computed<HelpFaqCategoryGroup[]>(() => {
    const outcome = this.searchOutcome();
    const source = outcome.kind === 'idle'
      ? this.visibleArticles()
      : outcome.results.map(r => r.article);

    const cat = this.selectedFaqCategory();
    const filtered = cat === 'all' ? source : source.filter(a => a.id === cat);

    return filtered
      .filter(article => article.faqs.length > 0)
      .map(article => ({ article, faqs: article.faqs }));
  });

  readonly quickSuggestions = computed<string[]>(() => {
    const ids = new Set(this.visibleArticles().map(a => a.id));
    const list: string[] = this.isAuthenticated()
      ? ['¿Cómo iniciar sesión?']
      : ['¿Cómo creo una cuenta?', '¿Cómo creo un catálogo?'];
    if (ids.has('productos-y-categorias')) list.push('¿Cómo agrego productos?');
    if (ids.has('pedidos-y-catalogo-publico')) list.push('¿Cómo funciona el sistema de pedidos?');
    if (ids.has('planes-pagos-y-gracia')) list.push('¿Qué incluye el plan gratuito?');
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
    const sub = this.currentSubscription();
    const parts: string[] = [];

    if (this.isAuthenticated() && profile) {
      parts.push('Hola soporte técnico de CatálogosQR, necesito apoyo con mi cuenta.');
      if (profile.businessName) parts.push(`Negocio: ${profile.businessName}`);
      parts.push(`Usuario: ${profile.displayName || profile.email} (${profile.isOwner ? 'Administrador' : profile.roleName || 'Colaborador'})`);
      if (sub?.effectivePlanCode) parts.push(`Plan: ${sub.effectivePlanCode}`);
      if (q) parts.push(`Consulta: "${q}"`);
    } else {
      parts.push(
        q
          ? `Hola equipo de CatálogosQR, tengo una consulta desde el Centro de Ayuda: "${q}". ¿Me pueden orientar?`
          : 'Hola equipo de CatálogosQR, estoy explorando la plataforma y me gustaría resolver algunas dudas.'
      );
    }

    return `https://wa.me/${digits}?text=${encodeURIComponent(parts.join('\n'))}`;
  });

  applySuggestion(text: string): void {
    this.query.set(text);
    this.selectedModuleId.set('all');
    this.selectedFaqCategory.set('all');
  }

  clearSearch(): void {
    this.query.set('');
  }

  selectModule(id: string): void {
    this.selectedModuleId.set(id);
    if (id === 'all') {
      this.expandedArticleId.set(null);
      if (this.requestedArticleId()) {
        void this.router.navigate(['/docs']);
      }
    } else {
      this.expandedArticleId.set(id);
      void this.router.navigate(['/docs', id]);
    }
  }

  selectFaqCategory(id: string): void {
    this.selectedFaqCategory.set(id);
  }

  toggleArticle(id: string): void {
    const isClosing = this.expandedArticleId() === id;
    if (isClosing) {
      this.expandedArticleId.set(null);
      if (this.requestedArticleId() === id) {
        this.selectedModuleId.set('all');
        void this.router.navigate(['/docs']);
      }
    } else {
      this.expandedArticleId.set(id);
      if (this.mode === 'docs' && !this.query().trim()) {
        void this.router.navigate(['/docs', id]);
      }
    }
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

  relatedArticlesFor(article: HelpArticle): HelpArticle[] {
    if (!article.relatedIds?.length) return [];
    const byId = new Map(this.visibleArticles().map(a => [a.id, a]));
    return article.relatedIds
      .map(id => byId.get(id))
      .filter((item): item is HelpArticle => Boolean(item));
  }

  adjacentArticles(articleId: string): { prev: HelpArticle | null; next: HelpArticle | null } {
    const list = this.visibleArticles();
    const index = list.findIndex(a => a.id === articleId);
    if (index < 0) return { prev: null, next: null };
    return {
      prev: index > 0 ? list[index - 1] : null,
      next: index < list.length - 1 ? list[index + 1] : null
    };
  }

  visibilityBadge(article: HelpArticle): string {
    if (article.visibility === 'admin') return 'Interna · Superadmin';
    if (article.visibility === 'public') return 'Guía pública';
    if (article.audience === 'owner') return 'Solo Propietario';
    return 'Cuenta activa';
  }

  backDestination(): string {
    return this.isAuthenticated() ? '/app' : '/';
  }

  backLabel(): string {
    return this.isAuthenticated() ? '← Volver al panel' : '← Inicio';
  }

  private updateSeoMetadata(): void {
    const authed = this.isAuthenticated();
    const direct = this.activeDirectArticle();
    const status = this.directArticleStatus();

    let pageTitle = 'Centro de Ayuda | CatálogosQR';
    let description = 'Encuentra respuestas y guías paso a paso para crear tu catálogo QR, administrar productos, gestionar pedidos y conocer los planes de CatálogosQR.';
    let shouldIndex = !authed;

    if (status === 'restricted' || status === 'not_found') {
      pageTitle = 'Contenido restringido · Centro de Ayuda | CatálogosQR';
      description = 'Esta documentación requiere permisos adicionales o no está disponible.';
      shouldIndex = false;
    } else if (direct) {
      pageTitle = `${direct.title} · Centro de Ayuda | CatálogosQR`;
      description = direct.summary;
      shouldIndex = !authed && direct.visibility === 'public';
    } else if (this.mode === 'faq') {
      pageTitle = 'Preguntas Frecuentes (FAQ) | CatálogosQR';
      description = 'Resuelve dudas frecuentes sobre cuentas, catálogos QR, productos, pedidos, planes y métodos de pago en CatálogosQR.';
    } else if (this.mode === 'support') {
      pageTitle = 'Soporte Técnico | CatálogosQR';
      description = 'Canales de soporte técnico, guías de ayuda y asistencia personalizada para negocios que utilizan CatálogosQR.';
    }

    this.titleService.setTitle(pageTitle);
    this.metaService.updateTag({ name: 'description', content: description });
    this.metaService.updateTag({
      name: 'robots',
      content: shouldIndex ? 'index, follow' : 'noindex, nofollow'
    });
  }
}
