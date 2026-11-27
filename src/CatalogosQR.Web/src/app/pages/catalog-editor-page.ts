import { Component, HostListener, OnDestroy, OnInit, signal } from '@angular/core';
import { CurrencyPipe, DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { ApiService } from '../core/api.service';
import { CatalogDesignDetails, CatalogSummary, CategorySummary, ProductSummary, ProblemDetails, SubscriptionSummary } from '../core/contracts';
import { CATALOG_BACKGROUNDS, catalogBackgroundPreviewImage, catalogBackgroundThumbnail } from '../core/catalog-backgrounds';

@Component({
  selector: 'app-catalog-editor-page', standalone: true, imports: [FormsModule, RouterLink, CurrencyPipe, DatePipe],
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
  readonly selectedFile = signal<File | null>(null);
  readonly selectedFiles = signal<File[]>([]);
  readonly selectedFilePreviews = signal<string[]>([]);
  readonly selectedPrimaryIndex = signal(0);
  readonly enlargedProductImage = signal<string | null>(null);
  readonly imageUrls = signal<Record<string, string>>({});
  readonly design = signal<CatalogDesignDetails | null>(null);
  readonly logoUrl = signal<string | null>(null);
  readonly qrBlobUrl = signal<string | null>(null);
  readonly selectedLogo = signal<File | null>(null);
  readonly productLimit = signal<number | null>(null);
  readonly subscription = signal<SubscriptionSummary | null>(null);
  readonly backgroundPresets = CATALOG_BACKGROUNDS;
  catalogId = '';
  name = ''; description = ''; productIngredients = ''; categoryName = '';
  productName = ''; productDescription = ''; productSku = ''; productPrice = 0; productCurrency = 'MXN'; productCategoryId = '';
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
  async setPrimaryImage(imageId: string): Promise<void> { const product = this.editingProduct(); if (!product) return; this.busy.set(true); try { await this.api.setPrimaryImage(product.id, imageId); await this.loadProducts(); this.info.set('Imagen principal actualizada.'); } catch (error: unknown) { this.fail(error, 'No se pudo seleccionar la imagen principal.'); } finally { this.busy.set(false); } }
  requestDeleteProductImage(product: ProductSummary, imageId: string, isPrimary: boolean, event: Event): void {
    event.preventDefault();
    event.stopPropagation();
    this.deleteImageTarget.set({
      productId: product.id,
      imageId,
      isPrimary,
      remainingCount: Math.max(0, product.imageIds.length - 1)
    });
  }
  cancelDeleteProductImage(): void { this.deleteImageTarget.set(null); }
  async confirmDeleteProductImage(): Promise<void> {
    const target = this.deleteImageTarget();
    if (!target) return;
    this.busy.set(true);
    this.error.set('');
    this.info.set('');
    try {
      await this.api.deleteProductImage(target.productId, target.imageId);
      const urls = { ...this.imageUrls() };
      if (urls[target.imageId]) {
        URL.revokeObjectURL(urls[target.imageId]);
        delete urls[target.imageId];
        this.imageUrls.set(urls);
      }
      this.deleteImageTarget.set(null);
      await this.loadProducts();
      this.info.set(
        target.isPrimary && target.remainingCount > 0
          ? 'Imagen eliminada. Se asignó otra imagen como principal automáticamente.'
          : 'Imagen eliminada.'
      );
    } catch (error: unknown) {
      this.deleteImageTarget.set(null);
      this.fail(error, 'No se pudo eliminar la imagen del producto.');
    } finally {
      this.busy.set(false);
    }
  }
  backgroundThumbnail(code: string): string { return catalogBackgroundThumbnail(code); }
  previewBackground(): string | null { return catalogBackgroundPreviewImage(this.designBackground); }
  selectBackground(code: string): void { this.designBackground = code; }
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
    this.error.set(''); this.selectedFile.set(null); this.editingProductId.set(product?.id ?? null);
    this.productName = product?.name ?? ''; this.productDescription = product?.description ?? ''; this.productIngredients = product?.ingredients ?? ''; this.productSku = product?.sku ?? ''; this.productPrice = product?.price ?? 0; this.productCurrency = product?.currency ?? 'MXN'; this.productCategoryId = product?.categoryId ?? '';
    this.showProductForm.set(true);
    if (!product) {
      this.api.nextProductSku().then(res => {
        if (!this.editingProductId() && !this.productSku.trim()) this.productSku = res.sku;
      }).catch(() => {});
    }
  }
  cancelProduct(): void { this.showProductForm.set(false); this.editingProductId.set(null); this.selectedFile.set(null); this.selectedFiles.set([]); this.selectedFilePreviews().forEach(url => URL.revokeObjectURL(url)); this.selectedFilePreviews.set([]); }
  onFileSelected(event: Event): void { const input = event.target as HTMLInputElement; const incoming = Array.from(input.files ?? []); const files = [...this.selectedFiles(), ...incoming].slice(0, 3); this.selectedFilePreviews().forEach(url => URL.revokeObjectURL(url)); this.selectedFiles.set(files); this.selectedFilePreviews.set(files.map(file => URL.createObjectURL(file))); this.selectedFile.set(files[0] ?? null); input.value = ""; }
  removeSelectedFile(index: number): void { const files = this.selectedFiles().filter((_, i) => i !== index); this.selectedFilePreviews().forEach(url => URL.revokeObjectURL(url)); this.selectedFiles.set(files); this.selectedFilePreviews.set(files.map(file => URL.createObjectURL(file))); this.selectedPrimaryIndex.set(Math.min(this.selectedPrimaryIndex(), Math.max(0, files.length - 1))); }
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

  async saveProduct(): Promise<void> {
    this.error.set(''); this.info.set(''); this.busy.set(true);
    try {
      const body = { name: this.productName.trim(), description: this.productDescription.trim() || undefined, ingredients: this.productIngredients.trim() || undefined, sku: this.productSku.trim() || undefined, price: Number(this.productPrice), currency: this.productCurrency, categoryId: this.productCategoryId || null };
      const product = this.editingProductId() ? await this.api.updateProduct(this.catalogId, this.editingProductId()!, body) : await this.api.createProduct(this.catalogId, body);
      const uploaded: string[] = []; for (const file of this.selectedFiles()) { try { const result = await this.api.uploadImage(product.id, file) as { id?: string }; if (result.id) uploaded.push(result.id); } catch (error: unknown) { this.fail(error, "El producto se guardó, pero no pudimos subir una imagen."); break; } } if (uploaded[this.selectedPrimaryIndex()]) await this.api.setPrimaryImage(product.id, uploaded[this.selectedPrimaryIndex()]);
      this.cancelProduct(); await this.loadProducts();
      if (!this.error()) this.info.set(this.editingProductId() ? 'Producto actualizado.' : 'Producto guardado.');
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
      this.catalog.set(selected); this.name = selected.name; this.description = selected.description ?? ''; this.categories.set(categories); this.design.set(design); this.designTheme = design.themeCode; this.designFont = design.fontCode; this.designPrimary = design.primaryColor; this.designAccent = design.accentColor; this.designBrandName = design.brandName ?? ''; this.designBackground = design.backgroundCode || 'none'; this.subscription.set(subscription); this.productLimit.set(subscription.productLimit); await this.setProducts(products); await this.setLogo(design.logoId ?? null); await this.setQr(selected.status === 'Published' ? selected.slug : null);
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





