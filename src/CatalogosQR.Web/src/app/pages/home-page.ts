import { Component, OnInit, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { ApiService } from '../core/api.service';
import { PublicPlanSummary } from '../core/contracts';

@Component({
  selector: 'app-home-page', standalone: true, imports: [RouterLink],
  templateUrl: './home-page.html', styleUrl: './home-page.css',
})
export class HomePage implements OnInit {
  readonly freePlan = signal<PublicPlanSummary | null>(null);
  readonly paidPlans = signal<PublicPlanSummary[]>([]);

  constructor(private api: ApiService) {}

  async ngOnInit(): Promise<void> {
    void this.api.exchangeRateUsdMxn().catch(() => undefined);
    try {
      const plans = await this.api.publicPlans();
      this.freePlan.set(plans.find(plan => plan.code === 'FREE') ?? null);
      this.paidPlans.set(plans.filter(plan => plan.code !== 'FREE'));
    } catch {
      this.freePlan.set(null);
      this.paidPlans.set([]);
    }
  }

  productLimitText(): string {
    const limit = this.freePlan()?.productLimit;
    if (limit === undefined) return 'Consulta el límite vigente de tu plan.';
    if (limit < 0) return 'Productos sin límite';
    if (limit === 1) return '1 producto';
    if (limit === 0) return '0 productos';
    return `Hasta ${limit} productos`;
  }

  howToStartText(): string {
    const limit = this.freePlan()?.productLimit;
    if (limit === undefined) return 'Añade una categoría y consulta el límite vigente de tu plan para comenzar.';
    if (limit < 0) return 'Añade una categoría y productos sin límite para comenzar.';
    if (limit === 1) return 'Añade una categoría y 1 producto para comenzar.';
    return `Añade una categoría y hasta ${limit} productos para comenzar.`;
  }
}
