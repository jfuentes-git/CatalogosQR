import { Component, OnInit, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { ApiService } from '../core/api.service';
import { CatalogSummary, CatalogUsageSummary, ProblemDetails } from '../core/contracts';

@Component({
  selector: 'app-catalogs-page', standalone: true, imports: [FormsModule, RouterLink],
  templateUrl: './catalogs-page.html', styleUrl: './catalogs-page.css',
})
export class CatalogsPage implements OnInit {
  readonly catalogs = signal<CatalogSummary[]>([]);
  readonly usage = signal<CatalogUsageSummary | null>(null);
  readonly draftActive = signal<Record<string, boolean>>({});
  readonly savingId = signal<string | null>(null);
  readonly loading = signal(true);
  readonly error = signal('');
  readonly success = signal('');
  readonly busy = signal(false);
  readonly showForm = signal(false);
  name = ''; slug = ''; description = '';

  constructor(readonly api: ApiService) {}
  async ngOnInit(): Promise<void> { await this.load(); }

  usagePercent(used: number, limit: number): number {
    if (limit <= 0) return 0;
    return Math.min(100, Math.round((used / limit) * 100));
  }

  async create(): Promise<void> {
    this.error.set(''); this.success.set(''); this.busy.set(true);
    try {
      await this.api.createCatalog({ name: this.name.trim(), slug: this.slug.trim().toLowerCase(), description: this.description.trim() || undefined });
      this.name = ''; this.slug = ''; this.description = ''; this.showForm.set(false);
      await this.load();
    } catch (error: unknown) {
      const body = (error as { error?: ProblemDetails }).error;
      this.error.set(body?.detail || body?.title || 'No se pudo crear el catálogo. Puede que hayas alcanzado el límite de tu plan.');
    } finally { this.busy.set(false); }
  }

  isDraftActive(item: CatalogSummary): boolean {
    const map = this.draftActive();
    return item.id in map ? map[item.id] : item.status === 'Published';
  }

  toggleDraftActive(item: CatalogSummary, active: boolean): void {
    this.success.set(''); this.error.set('');
    this.draftActive.update(m => ({ ...m, [item.id]: active }));
  }

  hasStatusChange(item: CatalogSummary): boolean {
    return this.isDraftActive(item) !== (item.status === 'Published');
  }

  async saveStatus(item: CatalogSummary): Promise<void> {
    if (this.savingId()) return;
    this.savingId.set(item.id); this.error.set(''); this.success.set('');
    try {
      const active = this.isDraftActive(item);
      const updated = active ? await this.api.publishCatalog(item.id) : await this.api.unpublishCatalog(item.id);
      this.catalogs.update(list => list.map(c => c.id === updated.id ? updated : c));
      this.draftActive.update(m => ({ ...m, [updated.id]: updated.status === 'Published' }));
      this.success.set(updated.status === 'Published' ? `Catálogo "${updated.name}" activado.` : `Catálogo "${updated.name}" desactivado.`);
    } catch (error: unknown) {
      const body = (error as { error?: ProblemDetails }).error;
      this.error.set(body?.detail || body?.title || 'No se pudo actualizar el estado del catálogo.');
    } finally { this.savingId.set(null); }
  }

  private async load(): Promise<void> {
    this.loading.set(true);
    try {
      const [items, usage] = await Promise.all([
        this.api.catalogs(),
        this.api.catalogUsage().catch(() => null)
      ]);
      this.catalogs.set(items);
      this.usage.set(usage);
      const map: Record<string, boolean> = {};
      for (const c of items) map[c.id] = c.status === 'Published';
      this.draftActive.set(map);
    } catch {
      this.error.set('No pudimos consultar los catálogos.');
    } finally { this.loading.set(false); }
  }
}
