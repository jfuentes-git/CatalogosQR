import { Component, HostListener, OnDestroy, OnInit, signal } from '@angular/core';
import { CurrencyPipe, DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { ApiService } from '../core/api.service';
import { CatalogDesignDetails, CatalogSummary, CategorySummary, MasterProductSummary, ProductSummary, ProblemDetails, SubscriptionSummary } from '../core/contracts';
import { SearchableSelectComponent, SearchableSelectOption } from '../shared/searchable-select';
import {
  CATALOG_BACKGROUNDS,
  CATALOG_BACKGROUND_CATEGORIES,
  CatalogBackgroundCategory,
  CatalogBackgroundPreset,
  catalogBackgroundCategoryOf,
  catalogBackgroundPreviewImage,
  catalogBackgroundThumbnail
} from '../core/catalog-backgrounds';

@Component({
  selector: 'app-catalog-editor-page', standalone: true, imports: [FormsModule, RouterLink, CurrencyPipe, DatePipe, SearchableSelectComponent],
  templateUrl: './catalog-editor-page.html', styleUrl: './catalog-editor-page.css',
})
export class CatalogEditorPage implements OnInit, OnDestroy {
  readonly catalog = signal<CatalogSummary | null>(null);
  readonly categories = signal<CategorySummary[]>([]);
  readonly products = signal<ProductSummary[]>([]);
  readonly loading = signal(true); readonly busy = signal(false); readonly error = signal(''); readonly info = signal('');
  readonly alertModal = signal<{ title: string; message: string } | null>(null);
  readonly deleteImageTarget = signal<{ productId: string; imageId: string; isPrimary: boolean; remainingCount: number } | null>(null);
  readonly showProductForm = signal(false); readonly editingProductId = signal<string | null>(null); readonly editingCategoryId = signal<string | null>(null);
  readonly productSearch = signal('');
  readonly productCategoryFilter = signal('');
  readonly productPage = signal(1);
  readonly productPageSize = 10;
  readonly showLinkModal = signal(false);
  readonly linkModalError = signal('');
  readonly availableMasterProducts = signal<MasterProductSummary[]>([]);
  linkProductId = '';
  linkCategoryId = '';
  linkPriceOverride: number | null = null;
  linkShowRegularPrice = false;
  linkRegularPrice: number | null = null;
  readonly selectedFile = signal<File | null>(null);
  readonly selectedFiles = signal<File[]>([]);
  readonly selectedFilePreviews = signal<string[]>([]);
  readonly editingExistingImageIds = signal<string[]>([]);
  readonly pendingDeletedImageIds = signal<string[]>([]);
  readonly selectedPrimaryTarget = signal<{ kind: 'existing'; id: string } | { kind: 'new'; index: number } | null>(null);
  private initialExistingPrimaryImageId: string | null = null;
  private initialExistingImageCount = 0;
  readonly enlargedProductImage = signal<string | null>(null);
  readonly imageUrls = signal<Record<string, string>>({});
  readonly design = signal<CatalogDesignDetails | null>(null);
  readonly logoUrl = signal<string | null>(null);
  readonly qrBlobUrl = signal<string | null>(null);
  readonly selectedLogo = signal<File | null>(null);
  readonly productLimit = signal<number | null>(null);
  readonly subscription = signal<SubscriptionSummary | null>(null);
  readonly backgroundPresets = CATALOG_BACKGROUNDS;
  readonly backgroundCategories = CATALOG_BACKGROUND_CATEGORIES;
  selectedBackgroundCategory: CatalogBackgroundCategory = 'all';
  catalogId = '';
  name = ''; description = ''; productIngredients = ''; categoryName = '';
  productName = ''; productDescription = ''; productSku = ''; productPrice = 0; productShowRegularPrice = false; productRegularPrice: number | null = null; productCurrency = 'MXN'; productCategoryId = '';
  designTheme = 'classic'; designFont = 'sans'; designPrimary = '#118477'; designAccent = '#F0B36A'; designBrandName = '';
  designBackground = 'none';

  constructor(private route: ActivatedRoute, private api: ApiService) {}

  async ngOnInit(): Promise<void> {
    this.catalogId = this.route.snapshot.paramMap.get('catalogId') ?? '';
    if (this.catalogId) {
      sessionStorage.setItem('catalogosqr.last-editor-catalog-id', this.catalogId);
      localStorage.setItem('catalogosqr.last-editor-catalog-id', this.catalogId);
    }
    await this.load();
  }
  ngOnDestroy(): void { Object.values(this.imageUrls()).forEach(url => URL.revokeObjectURL(url)); this.selectedFilePreviews().forEach(url => URL.revokeObjectURL(url)); if (this.logoUrl()) URL.revokeObjectURL(this.logoUrl()!); if (this.qrBlobUrl()) URL.revokeObjectURL(this.qrBlobUrl()!); }
  qrUrl(): string | null { const catalog = this.catalog(); return catalog?.status === 'Published' ? this.qrBlobUrl() : null; }
  publicUrl(): string | null { const catalog = this.catalog(); return catalog?.status === 'Published' ? `${this.api.getPublicCatalogBaseUrl()}/${catalog.slug}` : null; }
  imageUrl(id: string): string | null { return this.imageUrls()[id] ?? null; }
  openProductImage(url: string): void { this.enlargedProductImage.set(url); }
  closeProductImage(): void { this.enlargedProductImage.set(null); }
  editingProduct(): ProductSummary | undefined { const id = this.editingProductId(); return this.products().find(product => product.id === id); }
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
  requestDeleteProductImage(product: ProductSummary, imageId: string, isPrimary: boolean, event: Event): void {
    event.preventDefault();
    event.stopPropagation();
    const totalAfterDelete = (this.editingExistingImageIds().length - 1) + this.selectedFiles().length;
    if (totalAfterDelete < 1) {
      const message = 'El producto debe conservar al menos una imagen. Sube otra imagen primero si deseas reemplazarla.';
      this.error.set(message);
      this.alertModal.set({ title: 'No se puede eliminar la última imagen', message });
      return;
    }
    this.deleteImageTarget.set({
      productId: product.id,
      imageId,
      isPrimary,
      remainingCount: totalAfterDelete
    });
  }
  cancelDeleteProductImage(): void { this.deleteImageTarget.set(null); }
  confirmDeleteProductImage(): void {
    const target = this.deleteImageTarget();
    if (!target) return;
    const remaining = this.editingExistingImageIds().filter(id => id !== target.imageId);
    this.editingExistingImageIds.set(remaining);
    if (!this.pendingDeletedImageIds().includes(target.imageId)) {
      this.pendingDeletedImageIds.set([...this.pendingDeletedImageIds(), target.imageId]);
    }
    const currentTarget = this.selectedPrimaryTarget();
    if (currentTarget?.kind === 'existing' && currentTarget.id === target.imageId) {
      if (remaining[0]) {
        this.selectedPrimaryTarget.set({ kind: 'existing', id: remaining[0] });
      } else if (this.selectedFiles().length > 0) {
        this.selectedPrimaryTarget.set({ kind: 'new', index: 0 });
      } else {
        this.selectedPrimaryTarget.set(null);
      }
    }
    this.deleteImageTarget.set(null);
  }
  backgroundThumbnail(code: string): string { return catalogBackgroundThumbnail(code); }
  previewBackground(): string | null { return catalogBackgroundPreviewImage(this.designBackground); }
  selectBackground(code: string): void { this.designBackground = code; }
  filteredBackgroundPresets(): readonly CatalogBackgroundPreset[] {
    if (this.selectedBackgroundCategory === 'all') return this.backgroundPresets;
    return this.backgroundPresets.filter(b => b.category === this.selectedBackgroundCategory);
  }
  backgroundCategoryCount(category: CatalogBackgroundCategory): number {
    if (category === 'all') return this.backgroundPresets.length;
    return this.backgroundPresets.filter(b => b.category === category).length;
  }
  productLimitText(): string {
    const limit = this.productLimit();
    if (limit === null) return 'El límite se consulta con el servicio.';
    if (limit < 0) return 'sin límite';
    if (limit === 1) return '1 producto';
    return `hasta ${limit} productos`;
  }
  atProductLimit(): boolean {
    const limit = this.productLimit();
    return limit !== null && limit >= 0 && this.products().length >= limit;
  }

  activeCategories(): CategorySummary[] {
    return this.categories().filter(c => c.isActive);
  }

  closeLinkExistingModal(): void {
    this.showLinkModal.set(false);
    this.linkModalError.set('');
  }

  async openLinkExistingModal(): Promise<void> {
    this.error.set('');
    this.info.set('');
    this.linkModalError.set('');
    this.linkProductId = '';
    this.linkCategoryId = '';
    this.linkPriceOverride = null;
    this.linkShowRegularPrice = false;
    this.linkRegularPrice = null;
    this.showLinkModal.set(true);
    try {
      const master = await this.api.masterProducts();
      const currentIds = new Set(this.products().map(p => p.id));
      const available = master.items.filter(p => !currentIds.has(p.id));
      this.availableMasterProducts.set(available);
      if (available.length) {
        this.linkProductId = available[0].id;
        this.linkPriceOverride = available[0].basePrice;
      }
    } catch (error: unknown) {
      const body = (error as { error?: ProblemDetails }).error;
      this.linkModalError.set(body?.detail || body?.title || 'No se pudieron consultar los productos existentes.');
    }
  }

  selectedLinkProductHasImage(): boolean {
    const found = this.availableMasterProducts().find(p => p.id === this.linkProductId);
    return (found?.imageIds?.length ?? 0) > 0;
  }

  onLinkProductChanged(productId: string): void {
    this.linkProductId = productId;
    this.linkModalError.set('');
    const found = this.availableMasterProducts().find(p => p.id === productId);
    if (found) this.linkPriceOverride = found.basePrice;
  }

  categorySelectOptions(): SearchableSelectOption[] {
    return this.activeCategories().map(c => ({ value: c.id, label: c.name }));
  }

  masterProductSelectOptions(): SearchableSelectOption[] {
    return this.availableMasterProducts().map(p => ({
      value: p.id,
      label: p.name,
      meta: `${p.sku || 'Sin SKU'} · Base $${p.basePrice}${!p.imageIds.length ? ' · Sin imagen' : ''}`
    }));
  }

  async confirmLinkExisting(): Promise<void> {
    if (!this.linkProductId) return;
    if (!this.selectedLinkProductHasImage()) {
      this.linkModalError.set('Este producto no tiene imágenes. Agrégale al menos una imagen en Productos antes de vincularlo a este catálogo.');
      return;
    }
    if (!this.linkCategoryId) {
      this.linkModalError.set('Debes seleccionar una categoría activa de este catálogo para vincular el producto.');
      return;
    }
    this.busy.set(true);
    this.error.set('');
    this.linkModalError.set('');
    this.info.set('');
    try {
      const found = this.availableMasterProducts().find(p => p.id === this.linkProductId);
      const effectivePrice = this.linkPriceOverride !== null ? Number(this.linkPriceOverride) : (found?.basePrice ?? 0);
      if (this.linkShowRegularPrice) {
        if (this.linkRegularPrice === null || Number(this.linkRegularPrice) <= effectivePrice) {
          this.linkModalError.set('El precio regular tachado debe ser mayor al precio final en este catálogo.');
          this.busy.set(false);
          return;
        }
      }
      const overrideVal = this.linkPriceOverride !== null && found && Number(this.linkPriceOverride) !== found.basePrice
        ? Number(this.linkPriceOverride)
        : null;
      await this.api.linkProductToCatalog(this.catalogId, {
        productId: this.linkProductId,
        categoryId: this.linkCategoryId,
        priceOverride: overrideVal,
        regularPrice: this.linkShowRegularPrice && this.linkRegularPrice !== null ? Number(this.linkRegularPrice) : null,
        sortOrder: this.products().length
      });
      this.closeLinkExistingModal();
      await this.loadProducts();
      this.info.set('Producto vinculado al catálogo sin duplicar fotos ni inventario.');
    } catch (error: unknown) {
      const body = (error as { error?: ProblemDetails }).error;
      this.linkModalError.set(body?.detail || body?.title || 'No se pudo vincular el producto al catálogo.');
    } finally {
      this.busy.set(false);
    }
  }

  async saveCatalog(): Promise<void> {
    this.error.set(''); this.busy.set(true);
    try { this.catalog.set(await this.api.updateCatalog(this.catalogId, { name: this.name.trim(), description: this.description.trim() || undefined })); this.info.set('Cambios guardados.'); }
    catch (error: unknown) { this.fail(error, 'No se pudieron guardar los cambios.'); }
    finally { this.busy.set(false); }
  }

  async publish(): Promise<void> {
    this.error.set(''); this.info.set(''); this.busy.set(true);
    try {
      const published = await this.api.publishCatalog(this.catalogId);
      this.catalog.set(published);
      await this.setQr(published.slug);
      this.info.set('Catálogo publicado. Tu QR ya está disponible.');
    }
    catch (error: unknown) { this.fail(error, 'No se pudo publicar. Agrega productos y revisa los límites de tu plan.'); }
    finally { this.busy.set(false); }
  }

  async saveCategory(): Promise<void> {
    const name = this.categoryName.trim(); if (!name) return;
    this.error.set(''); this.busy.set(true);
    try {
      if (this.editingCategoryId()) await this.api.updateCategory(this.catalogId, this.editingCategoryId()!, name, this.categories().find(x => x.id === this.editingCategoryId())?.sortOrder ?? 0);
      else await this.api.createCategory(this.catalogId, name);
      this.categoryName = ''; this.editingCategoryId.set(null); await this.loadCategories();
    } catch (error: unknown) { this.fail(error, 'No se pudo guardar la categoría. Es posible que hayas llegado al límite del plan gratuito.'); }
    finally { this.busy.set(false); }
  }

  editCategory(category: CategorySummary): void { this.editingCategoryId.set(category.id); this.categoryName = category.name; }
  cancelCategoryEdit(): void { this.editingCategoryId.set(null); this.categoryName = ''; }
  async deactivateCategory(category: CategorySummary): Promise<void> {
    if (!globalThis.confirm(`¿Desactivar la categoría "${category.name}"? Los productos asociados quedarán sin categoría.`)) return;
    try { await this.api.deactivateCategory(this.catalogId, category.id); await this.loadCategories(); await this.loadProducts(); }
    catch (error: unknown) { this.fail(error, 'No se pudo desactivar la categoría.'); }
  }

  beginProduct(product?: ProductSummary): void {
    if (product?.isReadOnly) {
      this.info.set('Este producto se conserva y puede consultarse, pero no puede modificarse con el límite vigente del plan Free.');
      return;
    }
    if (!product && this.atProductLimit()) {
      this.info.set('Alcanzaste el límite vigente de tu plan. Revisa las opciones Premium para agregar más productos.');
      return;
    }
    this.error.set(''); this.selectedFile.set(null); this.selectedFiles.set([]); this.selectedFilePreviews().forEach(url => URL.revokeObjectURL(url)); this.selectedFilePreviews.set([]); this.editingProductId.set(product?.id ?? null);
    const existingIds = [...(product?.imageIds ?? [])];
    this.editingExistingImageIds.set(existingIds);
    this.pendingDeletedImageIds.set([]);
    this.selectedPrimaryTarget.set(existingIds[0] ? { kind: 'existing', id: existingIds[0] } : null);
    this.initialExistingPrimaryImageId = existingIds[0] ?? null;
    this.initialExistingImageCount = existingIds.length;
    this.productName = product?.name ?? ''; this.productDescription = product?.description ?? ''; this.productIngredients = product?.ingredients ?? ''; this.productSku = product?.sku ?? ''; this.productPrice = product?.price ?? 0; this.productShowRegularPrice = product?.regularPrice != null && product.regularPrice > (product.price ?? 0); this.productRegularPrice = product?.regularPrice ?? null; this.productCurrency = product?.currency ?? 'MXN'; this.productCategoryId = product?.categoryId ?? '';
    this.showProductForm.set(true);
    setTimeout(() => {
      document.getElementById('catalog-products-section')?.scrollIntoView({ behavior: 'smooth', block: 'start' });
    }, 0);
    if (!product) {
      this.api.nextProductSku().then(res => {
        if (!this.editingProductId() && !this.productSku.trim()) this.productSku = res.sku;
      }).catch(() => {});
    }
  }
  cancelProduct(): void {
    this.showProductForm.set(false);
    this.editingProductId.set(null);
    this.editingExistingImageIds.set([]);
    this.pendingDeletedImageIds.set([]);
    this.selectedPrimaryTarget.set(null);
    this.initialExistingPrimaryImageId = null;
    this.initialExistingImageCount = 0;
    this.deleteImageTarget.set(null);
    this.selectedFile.set(null);
    this.selectedFiles.set([]);
    this.selectedFilePreviews().forEach(url => URL.revokeObjectURL(url));
    this.selectedFilePreviews.set([]);
    this.productShowRegularPrice = false;
    this.productRegularPrice = null;
  }
  discountSavings(price: number | null | undefined, regularPrice: number | null | undefined): number {
    const p = Number(price ?? 0);
    const r = Number(regularPrice ?? 0);
    return r > p && p >= 0 ? Math.round((r - p) * 100) / 100 : 0;
  }
  discountPercent(price: number | null | undefined, regularPrice: number | null | undefined): number {
    const p = Number(price ?? 0);
    const r = Number(regularPrice ?? 0);
    if (r <= 0 || r <= p || p < 0) return 0;
    return Math.round(((r - p) / r) * 100);
  }
  filteredCatalogProducts(): ProductSummary[] {
    const q = this.productSearch().trim().toLowerCase().normalize('NFD').replace(/[\u0300-\u036f]/g, '');
    const cat = this.productCategoryFilter();
    return this.products().filter(p => {
      if (cat && p.categoryId !== cat) return false;
      if (!q) return true;
      const haystack = `${p.name} ${p.sku ?? ''} ${p.description ?? ''}`.toLowerCase().normalize('NFD').replace(/[\u0300-\u036f]/g, '');
      return haystack.includes(q);
    });
  }

  totalCatalogProductPages(): number {
    return Math.max(1, Math.ceil(this.filteredCatalogProducts().length / this.productPageSize));
  }

  pagedCatalogProducts(): ProductSummary[] {
    const all = this.filteredCatalogProducts();
    const page = Math.min(this.productPage(), this.totalCatalogProductPages());
    const start = (page - 1) * this.productPageSize;
    return all.slice(start, start + this.productPageSize);
  }

  onCatalogProductSearchChange(value: string): void {
    this.productSearch.set(value);
    this.productPage.set(1);
  }

  onCatalogProductCategoryFilterChange(value: string): void {
    this.productCategoryFilter.set(value);
    this.productPage.set(1);
  }

  goToCatalogProductPage(page: number): void {
    this.productPage.set(Math.max(1, Math.min(this.totalCatalogProductPages(), page)));
  }

  onFileSelected(event: Event): void {
    const input = event.target as HTMLInputElement;
    const allowed = new Set(['image/jpeg', 'image/png', 'image/webp']);
    const maxAllowed = Math.max(0, 3 - this.editingExistingImageIds().length);
    const incoming = Array.from(input.files ?? []);
    const valid: File[] = [];
    for (const f of incoming) {
      if (!allowed.has(f.type) || f.size === 0 || f.size > 5 * 1024 * 1024) {
        const message = 'Cada imagen debe ser JPEG, PNG o WebP y pesar máximo 5 MB.';
        this.error.set(message);
        this.alertModal.set({ title: 'Imagen no válida', message });
        continue;
      }
      valid.push(f);
    }
    if (valid.length) {
      const files = [...this.selectedFiles(), ...valid].slice(0, maxAllowed);
      this.selectedFilePreviews().forEach(url => URL.revokeObjectURL(url));
      this.selectedFiles.set(files);
      this.selectedFilePreviews.set(files.map(file => URL.createObjectURL(file)));
      this.selectedFile.set(files[0] ?? null);
      if (!this.selectedPrimaryTarget() && files.length > 0) {
        this.selectedPrimaryTarget.set({ kind: 'new', index: 0 });
      }
    }
    input.value = '';
  }
  removeSelectedFile(index: number): void {
    const files = this.selectedFiles().filter((_, i) => i !== index);
    this.selectedFilePreviews().forEach(url => URL.revokeObjectURL(url));
    this.selectedFiles.set(files);
    this.selectedFilePreviews.set(files.map(file => URL.createObjectURL(file)));
    this.selectedFile.set(files[0] ?? null);
    const target = this.selectedPrimaryTarget();
    if (target?.kind === 'new') {
      if (target.index === index) {
        const firstExisting = this.editingExistingImageIds()[0];
        if (firstExisting) this.selectedPrimaryTarget.set({ kind: 'existing', id: firstExisting });
        else if (files.length > 0) this.selectedPrimaryTarget.set({ kind: 'new', index: 0 });
        else this.selectedPrimaryTarget.set(null);
      } else if (target.index > index) {
        this.selectedPrimaryTarget.set({ kind: 'new', index: target.index - 1 });
      }
    }
  }
  onLogoSelected(event: Event): void { const input = event.target as HTMLInputElement; this.selectedLogo.set(input.files?.[0] ?? null); }

  async saveDesign(): Promise<void> {
    this.error.set(''); this.info.set(''); this.busy.set(true);
    try {
      const updated = await this.api.updateCatalogDesign(this.catalogId, { themeCode: this.designTheme, fontCode: this.designFont, primaryColor: this.designPrimary, accentColor: this.designAccent, brandName: this.designBrandName.trim() || null, backgroundCode: this.designBackground });
      this.design.set(updated); this.info.set('Diseño del catálogo guardado.');
    } catch (error: unknown) { this.fail(error, 'No se pudo guardar el diseño. Confirma que Premium esté activo.'); }
    finally { this.busy.set(false); }
  }

  async uploadLogo(): Promise<void> {
    const file = this.selectedLogo(); if (!file) return;
    this.error.set(''); this.info.set(''); this.busy.set(true);
    try {
      const result = await this.api.uploadCatalogLogo(this.catalogId, file);
      const updated = { ...this.design()!, logoId: result.id }; this.design.set(updated); this.selectedLogo.set(null);
      const input = globalThis.document.querySelector<HTMLInputElement>('#catalog-logo'); if (input) input.value = '';
      if (this.logoUrl()) URL.revokeObjectURL(this.logoUrl()!);
      this.logoUrl.set(URL.createObjectURL(await this.api.designLogoBlob(result.id)));
      this.info.set('Logo actualizado.');
    } catch (error: unknown) { this.fail(error, 'No se pudo cargar el logo. Usa JPEG, PNG o WebP de hasta 5 MB.'); }
    finally { this.busy.set(false); }
  }

  hasRequiredProductImage(): boolean {
    return this.editingExistingImageIds().length + this.selectedFiles().length > 0;
  }

  async saveProduct(): Promise<void> {
    if (!this.productCategoryId) {
      const message = 'Debes seleccionar una categoría activa de este catálogo para guardar el producto.';
      this.error.set(message);
      this.alertModal.set({ title: 'Categoría requerida', message });
      return;
    }
    if (!this.hasRequiredProductImage()) {
      const message = 'Debes agregar al menos una imagen para guardar el producto.';
      this.error.set(message);
      this.alertModal.set({ title: 'Imagen requerida', message });
      return;
    }
    if (this.productShowRegularPrice) {
      if (this.productRegularPrice === null || Number(this.productRegularPrice) <= Number(this.productPrice)) {
        const message = 'El precio habitual debe ser mayor al precio de venta en este catálogo.';
        this.error.set(message);
        this.alertModal.set({ title: 'Precio habitual no válido', message });
        return;
      }
    }
    this.error.set(''); this.info.set(''); this.busy.set(true);
    try {
      const isEditing = !!this.editingProductId();
      const body = { name: this.productName.trim(), description: this.productDescription.trim() || undefined, ingredients: this.productIngredients.trim() || undefined, sku: this.productSku.trim() || undefined, price: Number(this.productPrice), regularPrice: this.productShowRegularPrice && this.productRegularPrice !== null ? Number(this.productRegularPrice) : null, currency: this.productCurrency, categoryId: this.productCategoryId };
      const product = isEditing ? await this.api.updateProduct(this.catalogId, this.editingProductId()!, body) : await this.api.createProduct(this.catalogId, body);

      let serverImageCount = isEditing ? this.initialExistingImageCount : 0;
      const pendingDeletes = isEditing ? [...this.pendingDeletedImageIds()] : [];
      const deferredDeletes: string[] = [];

      // Fase 1: eliminar primero las imágenes marcadas sin bajar de 1 (libera cupo de 3 si se subirán nuevas)
      for (const imgId of pendingDeletes) {
        if (serverImageCount > 1) {
          await this.api.deleteProductImage(product.id, imgId);
          serverImageCount--;
        } else {
          deferredDeletes.push(imgId);
        }
      }

      // Fase 2: subir nuevas imágenes
      const uploaded: string[] = [];
      for (const file of this.selectedFiles()) {
        try {
          const result = await this.api.uploadImage(product.id, file) as { id?: string };
          if (result.id) {
            uploaded.push(result.id);
            serverImageCount++;
          }
        } catch (error: unknown) {
          const errBody = (error as { error?: ProblemDetails }).error;
          const message = errBody?.detail || errBody?.title || 'El producto se guardó, pero no pudimos subir una imagen.';
          this.error.set(message);
          this.alertModal.set({ title: 'No se pudo subir la imagen', message });
          break;
        }
      }

      // Fase 3: eliminar cualquier imagen pendiente que era la última antes de subir la(s) nueva(s)
      if (!this.error()) {
        for (const imgId of deferredDeletes) {
          await this.api.deleteProductImage(product.id, imgId);
        }
      }

      // Fase 4: aplicar la imagen principal elegida
      const primaryTarget = this.selectedPrimaryTarget();
      if (primaryTarget?.kind === 'new' && uploaded[primaryTarget.index]) {
        await this.api.setPrimaryImage(product.id, uploaded[primaryTarget.index]);
      } else if (primaryTarget?.kind === 'existing' && (primaryTarget.id !== this.initialExistingPrimaryImageId || pendingDeletes.includes(this.initialExistingPrimaryImageId ?? ''))) {
        await this.api.setPrimaryImage(product.id, primaryTarget.id);
      }

      this.cancelProduct(); await this.loadProducts();
      if (!this.error()) this.info.set(isEditing ? 'Producto actualizado.' : 'Producto guardado.');
    } catch (error: unknown) {
      const body = (error as { error?: ProblemDetails }).error;
      const message = body?.detail || body?.title || 'No se pudo guardar el producto. Revisa el límite de productos de tu plan.';
      this.error.set(message);
      this.alertModal.set({ title: 'No se pudo guardar el producto', message });
    }
    finally { this.busy.set(false); }
  }

  async archiveProduct(product: ProductSummary): Promise<void> {
    if (!globalThis.confirm(`¿Archivar "${product.name}"?`)) return;
    try { await this.api.archiveProduct(this.catalogId, product.id); await this.loadProducts(); }
    catch (error: unknown) { this.fail(error, 'No se pudo archivar el producto.'); }
  }

  async archiveCatalog(): Promise<void> {
    if (!globalThis.confirm('¿Archivar este catálogo? Se conservará la información, pero ya no aparecerá públicamente.')) return;
    try { await this.api.archiveCatalog(this.catalogId); globalThis.location.assign('/app/catalogs'); }
    catch (error: unknown) { this.fail(error, 'No se pudo archivar el catálogo.'); }
  }

  private async load(): Promise<void> {
    this.loading.set(true); this.error.set('');
    try {
      const [catalogs, categories, products, design, subscription] = await Promise.all([this.api.catalogs(), this.api.categories(this.catalogId), this.api.products(this.catalogId), this.api.catalogDesign(this.catalogId), this.api.currentSubscription()]);
      const selected = catalogs.find(x => x.id === this.catalogId);
      if (!selected) throw new Error('Catálogo no encontrado.');
      this.catalog.set(selected); this.name = selected.name; this.description = selected.description ?? ''; this.categories.set(categories); this.design.set(design); this.designTheme = design.themeCode; this.designFont = design.fontCode; this.designPrimary = design.primaryColor; this.designAccent = design.accentColor; this.designBrandName = design.brandName ?? ''; this.designBackground = design.backgroundCode || 'none'; this.selectedBackgroundCategory = this.designBackground !== 'none' ? catalogBackgroundCategoryOf(this.designBackground) : 'all'; this.subscription.set(subscription); this.productLimit.set(subscription.productLimit); await this.setProducts(products); await this.setLogo(design.logoId ?? null); await this.setQr(selected.status === 'Published' ? selected.slug : null);
    } catch { this.error.set('No pudimos cargar este catálogo. Comprueba que pertenezca a tu negocio.'); }
    finally { this.loading.set(false); }
  }
  private async loadCategories(): Promise<void> { this.categories.set(await this.api.categories(this.catalogId)); }
  private async loadProducts(): Promise<void> { await this.setProducts(await this.api.products(this.catalogId)); }
  private async setProducts(products: ProductSummary[]): Promise<void> {
    this.products.set(products);
    const urls = { ...this.imageUrls() };
    const ids = [...new Set(products.flatMap(product => product.imageIds))].filter(id => !urls[id]);
    await Promise.all(ids.map(async id => { try { urls[id] = URL.createObjectURL(await this.api.imageBlob(id)); } catch { /* Una imagen privada puede no estar disponible. */ } }));
    this.imageUrls.set(urls);
  }
  private async setLogo(id: string | null): Promise<void> {
    if (this.logoUrl()) URL.revokeObjectURL(this.logoUrl()!);
    this.logoUrl.set(null);
    if (id) { try { this.logoUrl.set(URL.createObjectURL(await this.api.designLogoBlob(id))); } catch { /* Si Premium ya no está activo el backend no sirve el logo. */ } }
  }
  private async setQr(slug: string | null): Promise<void> {
    if (this.qrBlobUrl()) {
      URL.revokeObjectURL(this.qrBlobUrl()!);
      this.qrBlobUrl.set(null);
    }
    if (!slug) return;
    try {
      this.qrBlobUrl.set(URL.createObjectURL(await this.api.qrBlob(slug)));
    } catch { /* Si falla la carga del blob, el getter usa la URL directa como fallback */ }
  }
  downloadQrPng(): void {
    const url = this.qrUrl();
    if (!url) return;
    const img = new Image();
    img.crossOrigin = 'anonymous';
    img.onload = () => {
      const canvas = document.createElement('canvas');
      canvas.width = 1200;
      canvas.height = 2100;
      const ctx = canvas.getContext('2d');
      if (!ctx) return;
      ctx.drawImage(img, 0, 0, 1200, 2100);
      const a = document.createElement('a');
      a.download = `poster-qr-${this.catalog()?.slug || 'catalogo'}.png`;
      a.href = canvas.toDataURL('image/png');
      a.click();
    };
    img.src = url;
  }

  closeAlertModal(): void { this.alertModal.set(null); }

  @HostListener('window:keydown.escape')
  onEscape(): void {
    if (this.deleteImageTarget()) this.cancelDeleteProductImage();
    else if (this.alertModal()) this.closeAlertModal();
  }

  private fail(error: unknown, fallback: string): void { const body = (error as { error?: ProblemDetails }).error; this.error.set(body?.detail || body?.title || fallback); }
}





