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
  async ngOnInit(): Promise<void> {
    try {
      const [catalogs, subscription] = await Promise.all([this.api.catalogs(), this.api.currentSubscription()]);
      this.catalogs.set(catalogs ?? []);
      this.subscription.set(subscription);
      const products = await Promise.all((catalogs ?? []).map(catalog => this.api.products(catalog.id)));
      this.productCount.set(products.reduce((total, items) => total + (items?.length ?? 0), 0));
    } catch (error: unknown) {
      console.error('Error cargando el espacio de trabajo:', error);
      const status = (error as { status?: number })?.status;
      this.error.set(status === 401 ? 'Tu sesión expiró. Inicia sesión nuevamente.' : status === 403 ? 'Tu usuario no tiene acceso a este espacio de trabajo.' : 'No pudimos cargar tu espacio de trabajo. Intenta nuevamente.');
    } finally {
      this.loading.set(false);
    }
  }
  statusLabel(status?: string): string { return status === 'Active' ? 'Activa' : status === 'PendingActivation' ? 'Pendiente de activaciÃ³n' : status ?? 'Sin suscripciÃ³n'; }
}

