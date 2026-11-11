import { Component, Input, OnInit, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { ApiService } from '../core/api.service';
import { PublicPlanSummary } from '../core/contracts';

@Component({
  selector: 'app-help-page', standalone: true, imports: [RouterLink],
  templateUrl: './help-page.html', styleUrl: './help-page.css',
})
export class HelpPage implements OnInit {
  @Input() mode = 'docs';
  readonly freePlan = signal<PublicPlanSummary | null>(null);
  constructor(private api: ApiService) {}
  async ngOnInit(): Promise<void> {
    if (this.mode !== 'faq') return;
    try { this.freePlan.set((await this.api.publicPlans()).find(plan => plan.code === 'FREE') ?? null); }
    catch { this.freePlan.set(null); }
  }
  productLimitText(): string {
    const limit = this.freePlan()?.productLimit;
    if (limit === undefined) return 'consulta el límite vigente de su plan';
    if (limit < 0) return 'productos sin límite';
    if (limit === 1) return '1 producto';
    return `hasta ${limit} productos`;
  }
}
