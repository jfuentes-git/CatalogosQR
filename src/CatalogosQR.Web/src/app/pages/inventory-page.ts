import { Component, OnInit, signal } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { ApiService } from '../core/api.service';
import { CatalogSummary, InventoryItemSummary, InventoryMovementSummary, InventorySettingsSummary, ProductSummary } from '../core/contracts';

@Component({
  selector: 'app-inventory-page', standalone: true, imports: [FormsModule, DatePipe, DecimalPipe],
  templateUrl: './inventory-page.html', styleUrl: './inventory-page.css',
})
export class InventoryPage implements OnInit {
  readonly items = signal<InventoryItemSummary[]>([]);
  readonly products = signal<ProductSummary[]>([]);
  readonly movements = signal<InventoryMovementSummary[]>([]);
  readonly settings = signal<InventorySettingsSummary>({ controlStockEnabled: false });
  readonly loading = signal(true);
  readonly saving = signal(false);
  readonly error = signal('');
  readonly success = signal('');
  productId = '';
  unitCode = 'pza';
  initialQuantity = 0;
  reorderLevel: number | null = null;
  movementProductId = '';
  movementType = 0;
  movementQuantity = 1;
  movementNote = '';

  constructor(private api: ApiService) {}

  async ngOnInit(): Promise<void> { await this.load(); }

  availableProducts(): ProductSummary[] {
    const configured = new Set(this.items().map(item => item.productId));
    return this.products().filter(product => product.status !== 'Archived' && !configured.has(product.id));
  }

  async load(): Promise<void> {
    this.loading.set(true);
    this.error.set('');
    try {
      const [settings, items, catalogs] = await Promise.all([this.api.inventorySettings(), this.api.inventoryItems(), this.api.catalogs()]);
      this.settings.set(settings);
      this.items.set(items);
      const lists = await Promise.all(catalogs.map((catalog: CatalogSummary) => this.api.products(catalog.id)));
      this.products.set(lists.flat());
      if (!this.movementProductId && items.length) this.movementProductId = items[0].productId;
      if (this.movementProductId) await this.loadMovements(this.movementProductId);
    } catch {
      this.error.set('No se pudo cargar el inventario. Verifica que el módulo esté activo para este negocio.');
    } finally { this.loading.set(false); }
  }

  async toggleStockControl(enabled: boolean): Promise<void> {
    try {
      const updated = await this.api.setControlStock(enabled);
      this.settings.set(updated);
      this.success.set(updated.controlStockEnabled ? 'Control de stock activado.' : 'Control de stock desactivado. Se conservan las existencias.');
    } catch { this.error.set('No se pudo actualizar el control de stock.'); await this.load(); }
  }

  async configureProduct(): Promise<void> {
    if (!this.productId || this.saving()) return;
    this.saving.set(true); this.error.set(''); this.success.set('');
    try {
      await this.api.configureInventoryItem(this.productId, this.unitCode, this.initialQuantity, this.reorderLevel);
      this.success.set('Producto agregado al inventario. La existencia inicial quedó registrada como movimiento.');
      this.productId = ''; this.initialQuantity = 0; this.reorderLevel = null;
      await this.load();
    } catch { this.error.set('No se pudo configurar el producto. Revisa sus datos e inténtalo de nuevo.'); }
    finally { this.saving.set(false); }
  }

  async loadMovements(productId: string): Promise<void> {
    this.movementProductId = productId;
    try { this.movements.set(await this.api.inventoryMovements(productId)); }
    catch { this.movements.set([]); }
  }

  async createMovement(): Promise<void> {
    if (!this.movementProductId || this.saving()) return;
    this.saving.set(true); this.error.set(''); this.success.set('');
    try {
      await this.api.createInventoryMovement(this.movementProductId, this.movementType, this.movementQuantity, this.movementNote.trim());
      this.success.set('Movimiento registrado.'); this.movementQuantity = 1; this.movementNote = '';
      await this.load();
    } catch { this.error.set('No se pudo registrar el movimiento. Verifica que una salida o ajuste no deje existencias negativas.'); }
    finally { this.saving.set(false); }
  }
}
