import { Component, OnInit, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { ApiService } from '../core/api.service';
import { CatalogSummary, ProblemDetails } from '../core/contracts';

@Component({
  selector: 'app-catalogs-page', standalone: true, imports: [FormsModule, RouterLink],
  templateUrl: './catalogs-page.html', styleUrl: './catalogs-page.css',
})
export class CatalogsPage implements OnInit {
  readonly catalogs = signal<CatalogSummary[]>([]); readonly loading = signal(true); readonly error = signal(''); readonly busy = signal(false); readonly showForm = signal(false);
  name = ''; slug = ''; description = '';
  constructor(private api: ApiService) {}
  async ngOnInit(): Promise<void> { await this.load(); }
  async create(): Promise<void> { this.error.set(''); this.busy.set(true); try { await this.api.createCatalog({ name: this.name.trim(), slug: this.slug.trim().toLowerCase(), description: this.description.trim() || undefined }); this.name = ''; this.slug = ''; this.description = ''; this.showForm.set(false); await this.load(); } catch (error: unknown) { const body = (error as { error?: ProblemDetails }).error; this.error.set(body?.detail || body?.title || 'No se pudo crear el catálogo. Puede que hayas alcanzado el límite de tu plan.'); } finally { this.busy.set(false); } }
  private async load(): Promise<void> { this.loading.set(true); try { this.catalogs.set(await this.api.catalogs()); } catch { this.error.set('No pudimos consultar los catálogos.'); } finally { this.loading.set(false); } }
}
