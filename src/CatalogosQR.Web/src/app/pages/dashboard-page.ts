import { Component, OnDestroy, OnInit, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { ApiService } from '../core/api.service';
import { CatalogSummary, SubscriptionSummary } from '../core/contracts';

@Component({
  selector: 'app-dashboard-page',
  standalone: true,
  imports: [RouterLink],
  templateUrl: './dashboard-page.html',
  styleUrl: './dashboard-page.css',
})
export class DashboardPage implements OnInit, OnDestroy {
  readonly catalogs = signal<CatalogSummary[]>([]);
  readonly subscription = signal<SubscriptionSummary | null>(null);
  readonly loading = signal(true);
  readonly error = signal('');
  readonly productCount = signal(0);
  readonly copiedSlug = signal<string | null>(null);
  readonly qrModal = signal<{ catalog: CatalogSummary; imageUrl: string; publicUrl: string } | null>(null);
  readonly qrLoading = signal(false);

  constructor(readonly api: ApiService) {}

  canManageCatalogs(): boolean {
    return this.api.hasRoleModule('CATALOGS');
  }

  async ngOnInit(): Promise<void> {
    try {
      if (!this.api.profileLoaded()) {
        try { await this.api.refreshProfile(); } catch {}
      }

      if (this.canManageCatalogs()) {
        const [catalogs, subscription] = await Promise.all([this.api.catalogs(), this.api.currentSubscription()]);
        this.catalogs.set(catalogs ?? []);
        this.subscription.set(subscription);
        const products = await Promise.all((catalogs ?? []).map(catalog => this.api.products(catalog.id)));
        this.productCount.set(products.reduce((total, items) => total + (items?.length ?? 0), 0));
      } else {
        const [activeCatalogs, subscription] = await Promise.all([this.api.activeBusinessCatalogs(), this.api.currentSubscription()]);
        this.catalogs.set(activeCatalogs ?? []);
        this.subscription.set(subscription);
      }
    } catch (error: unknown) {
      console.error('Error cargando el espacio de trabajo:', error);
      const status = (error as { status?: number })?.status;
      this.error.set(
        status === 401
          ? 'Tu sesión expiró. Inicia sesión nuevamente.'
          : status === 403
            ? 'Tu usuario no tiene acceso a este espacio de trabajo.'
            : 'No pudimos cargar tu espacio de trabajo. Intenta nuevamente.'
      );
    } finally {
      this.loading.set(false);
    }
  }

  ngOnDestroy(): void {
    const modal = this.qrModal();
    if (modal?.imageUrl) URL.revokeObjectURL(modal.imageUrl);
  }

  statusLabel(status?: string): string {
    return status === 'Active' ? 'Activa' : status === 'PendingActivation' ? 'Pendiente de activación' : status ?? 'Sin suscripción';
  }

  publicCatalogUrl(slug: string): string {
    return `${this.api.getPublicCatalogBaseUrl()}/${encodeURIComponent(slug)}`;
  }

  async copyCatalogLink(slug: string): Promise<void> {
    const url = this.publicCatalogUrl(slug);
    try {
      await navigator.clipboard.writeText(url);
      this.copiedSlug.set(slug);
      setTimeout(() => {
        if (this.copiedSlug() === slug) this.copiedSlug.set(null);
      }, 2200);
    } catch {
      window.prompt('Copia el enlace del catálogo:', url);
    }
  }

  async openQrModal(catalog: CatalogSummary): Promise<void> {
    this.closeQrModal();
    this.qrLoading.set(true);
    try {
      const blob = await this.api.qrBlob(catalog.slug);
      const imageUrl = URL.createObjectURL(blob);
      this.qrModal.set({ catalog, imageUrl, publicUrl: this.publicCatalogUrl(catalog.slug) });
    } catch {
      this.error.set('No se pudo cargar el código QR de este catálogo.');
    } finally {
      this.qrLoading.set(false);
    }
  }

  closeQrModal(): void {
    const modal = this.qrModal();
    if (modal?.imageUrl) URL.revokeObjectURL(modal.imageUrl);
    this.qrModal.set(null);
  }
}
