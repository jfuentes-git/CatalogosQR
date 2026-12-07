import { Component, HostListener, OnInit, computed, signal } from '@angular/core';
import { CurrencyPipe, DatePipe, DecimalPipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { ApiService } from '../core/api.service';
import { CatalogSummary, InventoryItemSummary, InventoryMovementSummary, InventorySettingsSummary, ProductSummary, RawMaterialListResponse, RawMaterialMovementSummary } from '../core/contracts';

type InventorySortColumn = 'productName' | 'sku' | 'categoryName' | 'productStatus' | 'reorderLevel' | 'quantityOnHand';

@Component({
  selector: 'app-inventory-page',
  standalone: true,
  imports: [FormsModule, CurrencyPipe, DatePipe, DecimalPipe, RouterLink],
  templateUrl: './inventory-page.html',
  styleUrl: './inventory-page.css',
})
export class InventoryPage implements OnInit {
  readonly activeTab = signal<'finished' | 'raw'>('finished');
  readonly items = signal<InventoryItemSummary[]>([]);
  readonly products = signal<ProductSummary[]>([]);
  readonly movements = signal<InventoryMovementSummary[]>([]);
  readonly settings = signal<InventorySettingsSummary>({ controlStockEnabled: false });

  readonly rawList = signal<RawMaterialListResponse | null>(null);
  readonly rawMovements = signal<RawMaterialMovementSummary[]>([]);
  rawMovementMaterialId = '';
  rawMovementType = 0;
  rawMovementQuantity = 1;
  rawMovementUnitCost: number | null = null;
  rawMovementNote = '';

  readonly filterQuery = signal('');
  readonly filterCategory = signal('');
  readonly filterStatus = signal('');
  readonly sortColumn = signal<InventorySortColumn>('productName');
  readonly sortDir = signal<'asc' | 'desc'>('asc');

  readonly showAddModal = signal(false);
  readonly loading = signal(true);
  readonly saving = signal(false);
  readonly error = signal('');
  readonly success = signal('');

  readonly categories = computed(() => {
    const names = new Set<string>();
    for (const item of this.items()) {
      if (item.categoryName) names.add(item.categoryName);
    }
    return Array.from(names).sort((a, b) => a.localeCompare(b, 'es'));
  });

  readonly hasActiveFilters = computed(() =>
    !!(this.filterQuery().trim() || this.filterCategory() || this.filterStatus())
  );

  readonly filteredItems = computed(() => {
    const q = this.filterQuery().trim().toLowerCase();
    const categoryTerm = this.filterCategory();
    const statusTerm = this.filterStatus();
    const col = this.sortColumn();
    const dir = this.sortDir() === 'asc' ? 1 : -1;

    const list = this.items().filter(item => {
      if (q) {
        const hay = `${item.productName} ${item.sku ?? ''} ${item.categoryName ?? ''}`.toLowerCase();
        if (!hay.includes(q)) return false;
      }
      if (categoryTerm === '__none__' && item.categoryName) return false;
      if (categoryTerm && categoryTerm !== '__none__' && item.categoryName !== categoryTerm) return false;
      if (statusTerm === 'LOW' && !item.isLowStock) return false;
      if (statusTerm && statusTerm !== 'LOW' && (item.productStatus || 'Active') !== statusTerm) return false;
      return true;
    });

    return [...list].sort((a, b) => {
      let cmp = 0;
      switch (col) {
        case 'productName': cmp = a.productName.localeCompare(b.productName, 'es'); break;
        case 'sku': cmp = (a.sku ?? '').localeCompare(b.sku ?? '', 'es'); break;
        case 'categoryName': cmp = (a.categoryName ?? '').localeCompare(b.categoryName ?? '', 'es'); break;
        case 'productStatus': cmp = this.productStatusLabel(a.productStatus).localeCompare(this.productStatusLabel(b.productStatus), 'es'); break;
        case 'reorderLevel': cmp = (a.reorderLevel ?? -1) - (b.reorderLevel ?? -1); break;
        case 'quantityOnHand': cmp = a.quantityOnHand - b.quantityOnHand; break;
      }
      return cmp * dir;
    });
  });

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

  @HostListener('window:keydown.escape')
  onEscape(): void {
    if (this.showAddModal()) this.closeAddModal();
  }

  toggleSort(col: InventorySortColumn): void {
    if (this.sortColumn() === col) {
      this.sortDir.update(d => d === 'asc' ? 'desc' : 'asc');
    } else {
      this.sortColumn.set(col);
      this.sortDir.set(col === 'quantityOnHand' || col === 'reorderLevel' ? 'desc' : 'asc');
    }
  }

  sortIndicator(col: InventorySortColumn): string {
    if (this.sortColumn() !== col) return '⇅';
    return this.sortDir() === 'asc' ? '▲' : '▼';
  }

  clearFilters(): void {
    this.filterQuery.set('');
    this.filterCategory.set('');
    this.filterStatus.set('');
  }

  productStatusLabel(status?: string): string {
    if (status === 'Archived') return 'Archivado';
    if (status === 'Inactive') return 'Inactivo';
    return 'Activo';
  }

  async openAddModal(): Promise<void> {
    this.error.set('');
    this.showAddModal.set(true);
    await this.loadMasterProductsForPicker();
  }

  closeAddModal(): void {
    this.showAddModal.set(false);
  }

  availableProducts(): ProductSummary[] {
    const configured = new Set(this.items().map(item => item.productId));
    const seen = new Set<string>();
    const out: ProductSummary[] = [];
    for (const product of this.products()) {
      if (product.status === 'Archived' || configured.has(product.id) || seen.has(product.id)) continue;
      seen.add(product.id);
      out.push(product);
    }
    return out;
  }

  movementTypeLabel(type: string): string {
    switch (type) {
      case 'Entry': return 'Entrada';
      case 'Exit': return 'Salida';
      case 'Adjustment': return 'Ajuste manual';
      case 'OrderReserve': return 'Reserva por pedido aceptado';
      case 'OrderRelease': return 'Liberación de reserva';
      case 'OrderDeduction': return 'Salida física por entrega';
      case 'OrderReturn': return 'Devolución por cancelación';
      default: return type;
    }
  }

  rawMovementTypeLabel(type: string): string {
    switch (type) {
      case 'Purchase': return 'Compra / Entrada';
      case 'ProductionOut': return 'Salida a producción / cocina';
      case 'Waste': return 'Merma';
      case 'Adjustment': return 'Ajuste manual';
      default: return type;
    }
  }

  async load(): Promise<void> {
    this.loading.set(true);
    this.error.set('');
    try {
      const [settings, items, raw] = await Promise.all([
        this.api.inventorySettings(),
        this.api.inventoryItems(),
        this.api.rawMaterials().catch(() => null)
      ]);
      this.settings.set(settings);
      this.items.set(items);
      this.rawList.set(raw);

      await this.loadMasterProductsForPicker();

      if (!this.movementProductId && items.length) this.movementProductId = items[0].productId;
      if (this.movementProductId) await this.loadMovements(this.movementProductId);

      const activeRaw = (raw?.items ?? []).filter(r => r.isActive);
      if (!this.rawMovementMaterialId && activeRaw.length) this.rawMovementMaterialId = activeRaw[0].id;
      if (this.rawMovementMaterialId) await this.loadRawMovements(this.rawMovementMaterialId);
    } catch {
      this.error.set('No se pudo cargar el inventario. Verifica que el módulo esté activo para este negocio.');
    } finally { this.loading.set(false); }
  }

  private async loadMasterProductsForPicker(): Promise<void> {
    if (!this.api.hasRoleModule('CATALOGS')) return;
    try {
      const master = await this.api.masterProducts();
      this.products.set(master.items.map(m => ({
        id: m.id,
        name: m.name,
        description: m.description ?? null,
        ingredients: m.ingredients ?? null,
        sku: m.sku ?? null,
        price: m.basePrice,
        currency: m.currency,
        status: m.status,
        categoryId: null,
        imageIds: m.imageIds
      })));
    } catch {
      try {
        const catalogs = await this.api.catalogs();
        const lists = await Promise.all(catalogs.map((catalog: CatalogSummary) => this.api.products(catalog.id)));
        this.products.set(lists.flat());
      } catch {
        this.products.set([]);
      }
    }
  }

  async loadRawMovements(rawMaterialId: string): Promise<void> {
    this.rawMovementMaterialId = rawMaterialId;
    try { this.rawMovements.set(await this.api.rawMaterialMovements(rawMaterialId)); }
    catch { this.rawMovements.set([]); }
  }

  async createRawMovement(): Promise<void> {
    if (!this.rawMovementMaterialId || this.saving()) return;
    this.saving.set(true); this.error.set(''); this.success.set('');
    try {
      await this.api.createRawMaterialMovement(this.rawMovementMaterialId, {
        movementType: this.rawMovementType,
        quantity: this.rawMovementQuantity,
        unitCost: this.rawMovementType === 0 ? this.rawMovementUnitCost : null,
        note: this.rawMovementNote.trim() || undefined
      });
      this.success.set('Movimiento de materia prima registrado.');
      this.rawMovementQuantity = 1;
      this.rawMovementUnitCost = null;
      this.rawMovementNote = '';
      await this.load();
    } catch {
      this.error.set('No se pudo registrar el movimiento de materia prima. Verifica que no deje existencias negativas.');
    } finally { this.saving.set(false); }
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
      this.showAddModal.set(false);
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
