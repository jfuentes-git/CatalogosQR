import { Component, EventEmitter, HostListener, Input, OnInit, Output, computed, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { ApiService } from '../core/api.service';
import { PublicPlanSummary } from '../core/contracts';
import {
  HELP_ARTICLES,
  HelpArticle,
  HelpModuleCode,
  filterVisibleHelpArticles,
  hydrateHelpArticlesWithPlans,
  resolveContextualHelpForUrl
} from './help-catalog';

@Component({
  selector: 'app-contextual-help-panel',
  standalone: true,
  imports: [RouterLink],
  templateUrl: './contextual-help-panel.html',
  styleUrl: './contextual-help-panel.css'
})
export class ContextualHelpPanel implements OnInit {
  @Input() currentUrl = '/app';
  @Output() closed = new EventEmitter<void>();
  @Output() openAssistant = new EventEmitter<void>();

  readonly plans = signal<PublicPlanSummary[]>([]);
  readonly selectedArticleId = signal<string | null>(null);

  constructor(readonly api: ApiService) {}

  ngOnInit(): void {
    this.api.publicPlans().then(list => this.plans.set(list)).catch(() => {});
  }

  @HostListener('window:keydown.escape')
  onEscape(): void {
    this.closed.emit();
  }

  readonly contextTarget = computed(() => resolveContextualHelpForUrl(this.currentUrl));

  readonly visibleArticles = computed<HelpArticle[]>(() => {
    const profile = this.api.currentProfile();
    const hydrated = hydrateHelpArticlesWithPlans(HELP_ARTICLES, this.plans());
    return filterVisibleHelpArticles(hydrated, {
      isAuthenticated: true,
      isOwner: this.api.isTenantOwner(),
      isPlatformAdmin: Boolean(profile?.isPlatformAdmin),
      hasModule: (code: HelpModuleCode) => this.api.hasModule(code)
    });
  });

  readonly primaryArticle = computed<HelpArticle | null>(() => {
    const visible = this.visibleArticles();
    const chosenId = this.selectedArticleId() ?? this.contextTarget().primaryArticleId;
    return visible.find(a => a.id === chosenId) ?? visible[0] ?? null;
  });

  readonly relatedArticles = computed<HelpArticle[]>(() => {
    const visible = this.visibleArticles();
    const active = this.primaryArticle();
    const target = this.contextTarget();
    const candidateIds = [target.primaryArticleId, ...target.secondaryArticleIds, ...(active?.relatedIds ?? [])];
    const unique: HelpArticle[] = [];
    const seen = new Set<string>(active ? [active.id] : []);

    for (const id of candidateIds) {
      if (seen.has(id)) continue;
      const found = visible.find(a => a.id === id);
      if (found) {
        seen.add(id);
        unique.push(found);
      }
    }
    return unique.slice(0, 4);
  });

  selectArticle(id: string): void {
    this.selectedArticleId.set(id);
  }

  switchToAssistant(): void {
    this.closed.emit();
    this.openAssistant.emit();
  }
}
