import { Component, OnInit, computed, signal } from '@angular/core';
import { CurrencyPipe, DecimalPipe } from '@angular/common';
import { RouterLink } from '@angular/router';
import { ApiService } from '../core/api.service';
import { DailySalesPoint, DashboardOverviewResponse, ProblemDetails } from '../core/contracts';

type RangeKey = 'today' | '7d' | '30d' | '90d';

@Component({
  selector: 'app-bi-dashboard-page',
  standalone: true,
  imports: [CurrencyPipe, DecimalPipe, RouterLink],
  templateUrl: './bi-dashboard-page.html',
  styleUrl: './bi-dashboard-page.css',
})
export class BiDashboardPage implements OnInit {
  readonly range = signal<RangeKey>('30d');
  readonly data = signal<DashboardOverviewResponse | null>(null);
  readonly loading = signal(true);
  readonly error = signal('');
  readonly hoveredDay = signal<DailySalesPoint | null>(null);

  readonly rangeOptions: { key: RangeKey; label: string }[] = [
    { key: 'today', label: 'Hoy' },
    { key: '7d', label: '7 días' },
    { key: '30d', label: '30 días' },
    { key: '90d', label: '90 días' },
  ];

  readonly maxDailyRevenue = computed(() => {
    const list = this.data()?.dailySales ?? [];
    return Math.max(1, ...list.map(p => p.revenue));
  });

  readonly maxPeakOrders = computed(() => {
    const list = this.data()?.peakHours ?? [];
    return Math.max(1, ...list.map(h => h.ordersCount));
  });

  constructor(readonly api: ApiService) {}

  async ngOnInit(): Promise<void> {
    await this.load();
  }

  async selectRange(key: RangeKey): Promise<void> {
    if (this.range() === key && this.data()) return;
    this.range.set(key);
    await this.load();
  }

  async load(): Promise<void> {
    this.loading.set(true);
    this.error.set('');
    this.hoveredDay.set(null);
    try {
      const overview = await this.api.dashboardOverview(this.range());
      this.data.set(overview);
    } catch (err: unknown) {
      const body = (err as { error?: ProblemDetails })?.error;
      this.error.set(body?.detail || body?.title || 'No se pudo cargar el Dashboard BI. Verifica que la expansión esté activa en tu plan.');
    } finally {
      this.loading.set(false);
    }
  }

  barHeightPercent(value: number, max: number): number {
    if (value <= 0 || max <= 0) return 4;
    return Math.max(8, Math.round((value / max) * 100));
  }

  showXAxisLabel(index: number, total: number): boolean {
    if (total <= 10) return true;
    if (total <= 31) return index % 5 === 0 || index === total - 1;
    return index % 15 === 0 || index === total - 1;
  }

  deltaText(delta?: number | null): string {
    if (delta === null || delta === undefined) return 'Sin comparativo';
    const sign = delta > 0 ? '+' : '';
    return `${sign}${delta.toFixed(1)}% vs periodo ant.`;
  }
}
