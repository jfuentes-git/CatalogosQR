import { CurrencyPipe, DecimalPipe } from '@angular/common';
import { Component, OnDestroy, OnInit, computed, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { ApiService } from '../core/api.service';
import {
  CatalogProductLinkInfo,
  MasterProductListResponse,
  MasterProductSummary,
  ProblemDetails,
  RawMaterialListResponse,
  RawMaterialSummary
} from '../core/contracts';

@Component({
  selector: 'app-products-page',
  standalone: true,
  imports: [CurrencyPipe, DecimalPipe, FormsModule, RouterLink],
  templateUrl: './products-page.html',
  styleUrl: './products-page.css',
})
export class ProductsPage implements OnInit, OnDestroy {
  readonly activeTab = signal<'finished' | 'raw'>('finished');
  readonly loading = signal(true);
  readonly busy = signal(false);
  readonly error = signal('');
  readonly success = signal('');

  readonly masterData = signal<MasterProductListResponse | null>(null);
  readonly rawData = signal<RawMaterialListResponse | null>(null);

  readonly searchFinished = signal('');
  readonly finishedPage = signal(1);
  readonly finishedPageSize = 10;
  readonly searchRaw = signal('');

  // Modal Producto terminado
  readonly finishedModalOpen = signal(false);
  readonly editingFinishedId = signal<string | null>(null);
  readonly editingFinishedCatalogs = signal<CatalogProductLinkInfo[]>([]);
  readonly editingFinishedImageIds = signal<string[]>([]);
  readonly pendingDeletedImageIds = signal<string[]>([]);
  readonly selectedPrimaryTarget = signal<{ kind: 'existing'; id: string } | { kind: 'new'; index: number } | null>(null);
  private initialExistingPrimaryImageId: string | null = null;
  private initialExistingImageCount = 0;
  readonly existingImageUrls = signal<Record<string, string>>({});
  readonly finishedSelectedFiles = signal<File[]>([]);
  readonly finishedSelectedPreviews = signal<string[]>([]);
  readonly deleteImageTarget = signal<{ imageId: string; isPrimary: boolean; remainingCount: number } | null>(null);
  readonly warningModal = signal<{ title: string; message: string } | null>(null);
  fName = '';
  fSku = '';
  fPrice: number | null = null;
  fSyncPriceToCatalogs = false;
  fDescription = '';
  fIngredients = '';
  private readonly syncPrefStorageKey = 'catalogosqr:master-product-sync-price';

  // Modal Materia prima
  readonly rawModalOpen = signal(false);
  readonly editingRawId = signal<string | null>(null);
  rName = '';
  rSku = '';
  rCategory = '';
  rUnitCode = 'kg';
  rInitialQuantity: number | null = 0;
  rReorderLevel: number | null = null;
  rUnitCost: number | null = null;
  rSupplierName = '';
  rNotes = '';
  rIsActive = true;

  readonly unitOptions = ['kg', 'g', 'L', 'ml', 'pza', 'caja', 'paquete', 'bolsa'];

  readonly filteredFinished = computed<MasterProductSummary[]>(() => {
    const items = this.masterData()?.items ?? [];
    const q = this.searchFinished().trim().toLowerCase();
    if (!q) return items;
    return items.filter(p =>
      p.name.toLowerCase().includes(q) ||
      (p.sku || '').toLowerCase().includes(q) ||
      p.catalogs.some(c => c.catalogName.toLowerCase().includes(q))
    );
  });

  readonly totalFinishedPages = computed(() =>
    Math.max(1, Math.ceil(this.filteredFinished().length / this.finishedPageSize))
  );

  readonly pagedFinished = computed<MasterProductSummary[]>(() => {
    const page = Math.min(this.finishedPage(), this.totalFinishedPages());
    const start = (page - 1) * this.finishedPageSize;
    return this.filteredFinished().slice(start, start + this.finishedPageSize);
  });

  onSearchFinishedChange(value: string): void {
    this.searchFinished.set(value);
    this.finishedPage.set(1);
  }

  goToFinishedPage(page: number): void {
    this.finishedPage.set(Math.max(1, Math.min(this.totalFinishedPages(), page)));
  }

  readonly filteredRaw = computed<RawMaterialSummary[]>(() => {
    const items = this.rawData()?.items ?? [];
    const q = this.searchRaw().trim().toLowerCase();
    if (!q) return items;
    return items.filter(r =>
      r.name.toLowerCase().includes(q) ||
      (r.sku || '').toLowerCase().includes(q) ||
      (r.category || '').toLowerCase().includes(q) ||
      (r.supplierName || '').toLowerCase().includes(q)
    );
  });

  constructor(readonly api: ApiService) {}

  async ngOnInit(): Promise<void> {
    await this.loadAll();
  }

  ngOnDestroy(): void {
    this.clearFinishedSelectedFiles();
    Object.values(this.existingImageUrls()).forEach(url => URL.revokeObjectURL(url));
  }

  hasRequiredFinishedImage(): boolean {
    return this.editingFinishedImageIds().length + this.finishedSelectedFiles().length > 0;
  }

  existingImageUrl(imageId: string): string | null {
    return this.existingImageUrls()[imageId] ?? null;
  }

  onFinishedFilesSelected(event: Event): void {
    const input = event.target as HTMLInputElement;
    const allowed = new Set(['image/jpeg', 'image/png', 'image/webp']);
    const maxAllowed = Math.max(0, 3 - this.editingFinishedImageIds().length);
    const incoming = Array.from(input.files ?? []);
    const valid: File[] = [];
    for (const f of incoming) {
      if (!allowed.has(f.type) || f.size === 0 || f.size > 5 * 1024 * 1024) {
        this.warningModal.set({
          title: 'Imagen no válida',
          message: 'Cada imagen debe ser JPEG, PNG o WebP y pesar máximo 5 MB.'
        });
        continue;
      }
      valid.push(f);
    }
    if (valid.length) {
      const files = [...this.finishedSelectedFiles(), ...valid].slice(0, maxAllowed);
      this.finishedSelectedPreviews().forEach(url => URL.revokeObjectURL(url));
      this.finishedSelectedFiles.set(files);
      this.finishedSelectedPreviews.set(files.map(f => URL.createObjectURL(f)));
      if (!this.selectedPrimaryTarget() && files.length > 0) {
        this.selectedPrimaryTarget.set({ kind: 'new', index: 0 });
      }
    }
    input.value = '';
  }

  removeFinishedSelectedFile(index: number): void {
    const files = this.finishedSelectedFiles().filter((_, i) => i !== index);
    this.finishedSelectedPreviews().forEach(url => URL.revokeObjectURL(url));
    this.finishedSelectedFiles.set(files);
    this.finishedSelectedPreviews.set(files.map(f => URL.createObjectURL(f)));
    const target = this.selectedPrimaryTarget();
    if (target?.kind === 'new') {
      if (target.index === index) {
        const firstExisting = this.editingFinishedImageIds()[0];
        if (firstExisting) this.selectedPrimaryTarget.set({ kind: 'existing', id: firstExisting });
        else if (files.length > 0) this.selectedPrimaryTarget.set({ kind: 'new', index: 0 });
        else this.selectedPrimaryTarget.set(null);
      } else if (target.index > index) {
        this.selectedPrimaryTarget.set({ kind: 'new', index: target.index - 1 });
      }
    }
  }

  private getSavedSyncPref(productId: string): boolean {
    try {
      const raw = localStorage.getItem(this.syncPrefStorageKey);
      if (!raw) return false;
      const map = JSON.parse(raw) as Record<string, boolean>;
      return map[productId] === true;
    } catch {
      return false;
    }
  }
  private setSavedSyncPref(productId: string, value: boolean): void {
    try {
      const raw = localStorage.getItem(this.syncPrefStorageKey);
      const map = raw ? (JSON.parse(raw) as Record<string, boolean>) : {};
      map[productId] = value;
      localStorage.setItem(this.syncPrefStorageKey, JSON.stringify(map));
    } catch {
      // Ignorar si localStorage no está disponible
    }
  }
  private clearFinishedSelectedFiles(): void {
    this.finishedSelectedPreviews().forEach(url => URL.revokeObjectURL(url));
    this.finishedSelectedFiles.set([]);
    this.finishedSelectedPreviews.set([]);
  }

  async loadAll(): Promise<void> {
    this.loading.set(true);
    this.error.set('');
    try {
      const [master, raw] = await Promise.all([
        this.api.masterProducts(),
        this.api.rawMaterials()
      ]);
      this.masterData.set(master);
      this.rawData.set(raw);
    } catch (err: unknown) {
      this.error.set(this.extractError(err, 'No se pudo cargar el maestro de productos.'));
    } finally {
      this.loading.set(false);
    }
  }

  openCreateFinished(): void {
    this.editingFinishedId.set(null);
    this.editingFinishedCatalogs.set([]);
    this.editingFinishedImageIds.set([]);
    this.pendingDeletedImageIds.set([]);
    this.selectedPrimaryTarget.set(null);
    this.initialExistingPrimaryImageId = null;
    this.initialExistingImageCount = 0;
    this.clearFinishedSelectedFiles();
    this.fName = '';
    this.fSku = '';
    this.fPrice = null;
    this.fSyncPriceToCatalogs = false;
    this.fDescription = '';
    this.fIngredients = '';
    this.error.set('');
    this.finishedModalOpen.set(true);
  }

  openEditFinished(item: MasterProductSummary): void {
    this.editingFinishedId.set(item.id);
    this.editingFinishedCatalogs.set(item.catalogs ?? []);
    const ids = [...(item.imageIds ?? [])];
    this.editingFinishedImageIds.set(ids);
    this.pendingDeletedImageIds.set([]);
    this.selectedPrimaryTarget.set(ids[0] ? { kind: 'existing', id: ids[0] } : null);
    this.initialExistingPrimaryImageId = ids[0] ?? null;
    this.initialExistingImageCount = ids.length;
    this.clearFinishedSelectedFiles();
    this.fName = item.name;
    this.fSku = item.sku || '';
    this.fPrice = item.basePrice;
    this.fSyncPriceToCatalogs = this.getSavedSyncPref(item.id);
    this.fDescription = item.description || '';
    this.fIngredients = item.ingredients || '';
    this.error.set('');
    this.finishedModalOpen.set(true);
    void this.loadExistingImageUrls(ids);
  }

  private async loadExistingImageUrls(imageIds: string[]): Promise<void> {
    const urls = { ...this.existingImageUrls() };
    const missing = imageIds.filter(id => !urls[id]);
    if (!missing.length) return;
    await Promise.all(missing.map(async id => {
      try {
        urls[id] = URL.createObjectURL(await this.api.imageBlob(id));
      } catch {
        // Ignorar si una imagen privada no está disponible
      }
    }));
    this.existingImageUrls.set(urls);
  }

  isExistingPrimary(imageId: string): boolean {
    const t = this.selectedPrimaryTarget();
    return t?.kind === 'existing' && t.id === imageId;
  }

  isNewPrimary(index: number): boolean {
    const t = this.selectedPrimaryTarget();
    return t?.kind === 'new' && t.index === index;
  }

  selectPrimaryExistingImage(imageId: string): void {
    this.selectedPrimaryTarget.set({ kind: 'existing', id: imageId });
  }

  selectPrimaryNewImage(index: number): void {
    this.selectedPrimaryTarget.set({ kind: 'new', index });
  }

  requestDeleteExistingImage(imageId: string, isPrimary: boolean, event: Event): void {
    event.preventDefault();
    event.stopPropagation();
    const totalAfterDelete = (this.editingFinishedImageIds().length - 1) + this.finishedSelectedFiles().length;
    if (totalAfterDelete < 1) {
      this.warningModal.set({
        title: 'No se puede eliminar la última imagen',
        message: 'El producto debe conservar al menos una imagen. Sube otra imagen primero si deseas reemplazarla.'
      });
      return;
    }
    this.deleteImageTarget.set({
      imageId,
      isPrimary,
      remainingCount: totalAfterDelete
    });
  }

  cancelDeleteExistingImage(): void {
    this.deleteImageTarget.set(null);
  }

  closeWarningModal(): void {
    this.warningModal.set(null);
  }

  confirmDeleteExistingImage(): void {
    const target = this.deleteImageTarget();
    if (!target) return;
    const remaining = this.editingFinishedImageIds().filter(id => id !== target.imageId);
    this.editingFinishedImageIds.set(remaining);
    if (!this.pendingDeletedImageIds().includes(target.imageId)) {
      this.pendingDeletedImageIds.set([...this.pendingDeletedImageIds(), target.imageId]);
    }
    const currentTarget = this.selectedPrimaryTarget();
    if (currentTarget?.kind === 'existing' && currentTarget.id === target.imageId) {
      if (remaining[0]) {
        this.selectedPrimaryTarget.set({ kind: 'existing', id: remaining[0] });
      } else if (this.finishedSelectedFiles().length > 0) {
        this.selectedPrimaryTarget.set({ kind: 'new', index: 0 });
      } else {
        this.selectedPrimaryTarget.set(null);
      }
    }
    this.deleteImageTarget.set(null);
  }

  async saveFinished(): Promise<void> {
    if (!this.fName.trim() || this.fPrice === null || this.fPrice < 0) return;
    if (!this.hasRequiredFinishedImage()) {
      this.warningModal.set({
        title: 'Imagen requerida',
        message: 'Debes agregar al menos una imagen para guardar el producto.'
      });
      return;
    }
    this.busy.set(true);
    this.error.set('');
    this.success.set('');
    try {
      const payload = {
        name: this.fName.trim(),
        sku: this.fSku.trim() || undefined,
        price: Number(this.fPrice),
        currency: 'MXN',
        description: this.fDescription.trim() || undefined,
        ingredients: this.fIngredients.trim() || undefined
      };
      const editId = this.editingFinishedId();
      let savedProductId: string;
      if (editId) {
        const updated = await this.api.updateMasterProduct(editId, { ...payload, syncPriceToCatalogs: this.fSyncPriceToCatalogs });
        savedProductId = updated.id;
      } else {
        const created = await this.api.createMasterProduct(payload);
        savedProductId = created.id;
      }
      this.setSavedSyncPref(savedProductId, this.fSyncPriceToCatalogs);
      let serverImageCount = editId ? this.initialExistingImageCount : 0;
      const pendingDeletes = editId ? [...this.pendingDeletedImageIds()] : [];
      const deferredDeletes: string[] = [];

      // Fase 1: eliminar primero las imágenes marcadas sin bajar de 1 (libera cupo de 3 si se subirán nuevas)
      for (const imgId of pendingDeletes) {
        if (serverImageCount > 1) {
          await this.api.deleteProductImage(savedProductId, imgId);
          serverImageCount--;
        } else {
          deferredDeletes.push(imgId);
        }
      }

      // Fase 2: subir nuevas imágenes
      const uploadedIds: string[] = [];
      for (const file of this.finishedSelectedFiles()) {
        const res = await this.api.uploadImage(savedProductId, file) as { id?: string };
        if (res?.id) {
          uploadedIds.push(res.id);
          serverImageCount++;
        }
      }

      // Fase 3: eliminar cualquier imagen pendiente que era la última antes de subir la(s) nueva(s)
      for (const imgId of deferredDeletes) {
        await this.api.deleteProductImage(savedProductId, imgId);
      }

      // Fase 4: aplicar la imagen principal elegida
      const primaryTarget = this.selectedPrimaryTarget();
      if (primaryTarget?.kind === 'new' && uploadedIds[primaryTarget.index]) {
        await this.api.setPrimaryImage(savedProductId, uploadedIds[primaryTarget.index]);
      } else if (primaryTarget?.kind === 'existing' && (primaryTarget.id !== this.initialExistingPrimaryImageId || pendingDeletes.includes(this.initialExistingPrimaryImageId ?? ''))) {
        await this.api.setPrimaryImage(savedProductId, primaryTarget.id);
      }
      this.success.set(editId
        ? 'Producto terminado actualizado.'
        : 'Producto terminado creado en el maestro. Ya puedes agregarlo a tus catálogos.');
      this.closeFinishedModal();
      await this.loadAll();
    } catch (err: unknown) {
      const message = this.extractError(err, 'No se pudo guardar el producto terminado.');
      this.error.set(message);
      this.warningModal.set({ title: 'No se pudo guardar el producto', message });
    } finally {
      this.busy.set(false);
    }
  }

  async archiveFinished(item: MasterProductSummary): Promise<void> {
    if (!globalThis.confirm(`¿Archivar "${item.name}"? Se quitará de todos los catálogos donde esté vinculado.`)) return;
    this.busy.set(true);
    this.error.set('');
    this.success.set('');
    try {
      await this.api.archiveMasterProduct(item.id);
      this.success.set(`"${item.name}" fue archivado.`);
      await this.loadAll();
    } catch (err: unknown) {
      this.error.set(this.extractError(err, 'No se pudo archivar el producto.'));
    } finally {
      this.busy.set(false);
    }
  }

  openCreateRaw(): void {
    this.editingRawId.set(null);
    this.rName = '';
    this.rSku = '';
    this.rCategory = '';
    this.rUnitCode = 'kg';
    this.rInitialQuantity = 0;
    this.rReorderLevel = null;
    this.rUnitCost = null;
    this.rSupplierName = '';
    this.rNotes = '';
    this.rIsActive = true;
    this.error.set('');
    this.rawModalOpen.set(true);
  }

  openEditRaw(item: RawMaterialSummary): void {
    this.editingRawId.set(item.id);
    this.rName = item.name;
    this.rSku = item.sku || '';
    this.rCategory = item.category || '';
    this.rUnitCode = item.unitCode;
    this.rInitialQuantity = item.quantityOnHand;
    this.rReorderLevel = item.reorderLevel ?? null;
    this.rUnitCost = item.unitCost ?? null;
    this.rSupplierName = item.supplierName || '';
    this.rNotes = item.notes || '';
    this.rIsActive = item.isActive;
    this.error.set('');
    this.rawModalOpen.set(true);
  }

  async saveRaw(): Promise<void> {
    if (!this.rName.trim()) return;
    this.busy.set(true);
    this.error.set('');
    this.success.set('');
    try {
      const editId = this.editingRawId();
      if (editId) {
        await this.api.updateRawMaterial(editId, {
          name: this.rName.trim(),
          sku: this.rSku.trim() || undefined,
          category: this.rCategory.trim() || undefined,
          unitCode: this.rUnitCode,
          reorderLevel: this.rReorderLevel,
          unitCost: this.rUnitCost,
          currency: 'MXN',
          supplierName: this.rSupplierName.trim() || undefined,
          notes: this.rNotes.trim() || undefined,
          isActive: this.rIsActive
        });
        this.success.set('Materia prima actualizada.');
      } else {
        await this.api.createRawMaterial({
          name: this.rName.trim(),
          sku: this.rSku.trim() || undefined,
          category: this.rCategory.trim() || undefined,
          unitCode: this.rUnitCode,
          initialQuantity: Number(this.rInitialQuantity ?? 0),
          reorderLevel: this.rReorderLevel,
          unitCost: this.rUnitCost,
          currency: 'MXN',
          supplierName: this.rSupplierName.trim() || undefined,
          notes: this.rNotes.trim() || undefined
        });
        this.success.set('Materia prima registrada correctamente.');
      }
      this.rawModalOpen.set(false);
      await this.loadAll();
    } catch (err: unknown) {
      const message = this.extractError(err, 'No se pudo guardar la materia prima.');
      this.error.set(message);
      this.warningModal.set({ title: 'No se pudo guardar la materia prima', message });
    } finally {
      this.busy.set(false);
    }
  }

  closeFinishedModal(): void {
    this.finishedModalOpen.set(false);
    this.pendingDeletedImageIds.set([]);
    this.deleteImageTarget.set(null);
    this.clearFinishedSelectedFiles();
    this.error.set('');
  }

  closeRawModal(): void {
    this.rawModalOpen.set(false);
    this.error.set('');
  }

  private extractError(err: unknown, fallback: string): string {
    const body = (err as { error?: ProblemDetails })?.error;
    return body?.detail || body?.title || fallback;
  }
}
