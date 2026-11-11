import { Component, OnInit, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { ApiService } from '../core/api.service';
import { CatalogSummary, SubscriptionSummary } from '../core/contracts';

@Component({
  selector: 'app-dashboard-page', standalone: true, imports: [RouterLink],
  templateUrl: './dashboard-page.html', styleUrl: './dashboard-page.css',
})
export class DashboardPage implements OnInit {
  readonly catalogs = signal<CatalogSummary[]>([]); readonly subscription = signal<SubscriptionSummary | null>(null); readonly loading = signal(true); readonly error = signal(''); readonly productCount = signal(0);
  constructor(private api: ApiService) {}
  async ngOnInit(): Promise<void> { try { const [catalogs, subscription] = await Promise.all([this.api.catalogs(), this.api.currentSubscription()]); this.catalogs.set(catalogs); this.subscription.set(subscription); this.productCount.set((await Promise.all(catalogs.map(catalog => this.api.products(catalog.id)))).reduce((total, products) => total + products.length, 0)); } catch { this.error.set('No pudimos cargar tu espacio. Vuelve a iniciar sesión e intenta nuevamente.'); } finally { this.loading.set(false); } }
  statusLabel(status?: string): string { return status === 'Active' ? 'Activa' : status === 'PendingActivation' ? 'Pendiente de activación' : status ?? 'Sin suscripción'; }
}
