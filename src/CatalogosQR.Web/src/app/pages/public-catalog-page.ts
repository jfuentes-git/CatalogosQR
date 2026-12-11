import { Component, ElementRef, HostListener, OnDestroy, OnInit, ViewChild, signal } from '@angular/core';
import { CurrencyPipe, Location } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { Subscription } from 'rxjs';
import { ApiService } from '../core/api.service';
import { AuthService } from '../core/auth.service';
import { OrderFulfillmentType, PublicCatalog, PublicOrderReceipt, PublicProductSummary } from '../core/contracts';
import { catalogBackgroundImage } from '../core/catalog-backgrounds';
import { printComanda, printTicket, ThermalPrintData } from '../core/thermal-printer';

@Component({
  selector: 'app-public-catalog-page', standalone: true, imports: [CurrencyPipe, FormsModule, RouterLink],
  templateUrl: './public-catalog-page.html', styleUrl: './public-catalog-page.css',
})
export class PublicCatalogPage implements OnInit, OnDestroy {
  readonly catalog = signal<PublicCatalog | null>(null);
  readonly loading = signal(true);
  readonly error = signal('');
  readonly selectedCategory = signal<string | null>(null);
  readonly cart = signal<Record<string, number>>({});
  readonly productNotes = signal<Record<string, string>>({});
  readonly lightbox = signal<{ imageIds: string[]; index: number; productName: string } | null>(null);
  readonly selectedImages = signal<Record<string, string>>({});
  readonly imageUrls = signal<Record<string, string>>({});
  readonly logoUrl = signal<string | null>(null);
  readonly cartOpen = signal(false);
  readonly submitting = signal(false);
  readonly orderError = signal('');
  readonly receipt = signal<PublicOrderReceipt | null>(null);
  readonly orderSentModalOpen = signal(false);
  readonly whatsappLaunched = signal(false);
  readonly editingNoteProduct = signal<{ id: string; name: string } | null>(null);
  noteDraft = '';
  readonly whatsappFallbackUrl = signal('');
  readonly reloadingCatalog = signal(false);
  readonly editorCatalogId = signal<string | null>(null);
  readonly isReadOnlyPreview = signal(false);
  readonly lastSubmittedTicket = signal<ThermalPrintData | null>(null);
  @ViewChild('orderDialog') private orderDialog?: ElementRef<HTMLDialogElement>;
  @ViewChild('orderConfirmDialog') private orderConfirmDialog?: ElementRef<HTMLDialogElement>;
  @ViewChild('mapDialog') private mapDialog?: ElementRef<HTMLDialogElement>;
  @ViewChild('mapContainer') private mapContainer?: ElementRef<HTMLDivElement>;

  customerName = '';
  customerPhone = '';
  fulfillmentType: OrderFulfillmentType | null = null;
  deliveryAddress = '';
  tableNumber = '';
  notes = '';
  readonly customerLatitude = signal<number | null>(null);
  readonly customerLongitude = signal<number | null>(null);
  readonly mapDraftLat = signal<number | null>(null);
  readonly mapDraftLng = signal<number | null>(null);

  // Interactive OpenStreetMap / Leaflet address picker
  mapSearchQuery = '';
  readonly mapOpen = signal(false);
  readonly mapLoading = signal(false);
  readonly mapSearching = signal(false);
  readonly mapError = signal('');
  readonly mapSelectedAddress = signal('');
  readonly mapResults = signal<{ display_name: string; lat: string; lon: string }[]>([]);
  private leafletMap: any = null;
  private leafletMarker: any = null;
  private static leafletLoader?: Promise<any>;
  private idempotencyKey = crypto.randomUUID();
  private paramSub?: Subscription;

  constructor(private route: ActivatedRoute, private location: Location, public api: ApiService, public auth: AuthService) {}

  ngOnInit(): void {
    const navigationState = this.location.getState() as { catalogEditorId?: unknown };
    if (typeof navigationState.catalogEditorId === 'string' && /^[0-9a-f]{8}-[0-9a-f]{4}-[1-8][0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$/i.test(navigationState.catalogEditorId)) {
      this.editorCatalogId.set(navigationState.catalogEditorId);
    }
    this.isReadOnlyPreview.set(this.route.snapshot.queryParamMap.get('readonly') === '1');
    this.paramSub = this.route.paramMap.subscribe(params => {
      this.isReadOnlyPreview.set(this.route.snapshot.queryParamMap.get('readonly') === '1');
      void this.loadCatalogBySlug(params.get('slug') ?? '');
    });
  }

  private async loadCatalogBySlug(slug: string): Promise<void> {
    this.loading.set(true);
    this.error.set('');
    this.catalog.set(null);
    this.selectedCategory.set(null);
    Object.values(this.imageUrls()).forEach(url => URL.revokeObjectURL(url));
    this.imageUrls.set({});
    if (this.logoUrl()) {
      URL.revokeObjectURL(this.logoUrl()!);
      this.logoUrl.set(null);
    }
    try {
      const catalog = await this.api.publicCatalog(slug);
      this.catalog.set(this.isReadOnlyPreview() ? { ...catalog, ordersEnabled: false } : catalog);
      this.fulfillmentType = this.defaultFulfillmentType();
      this.loadImageBlobs(catalog);
    } catch {
      this.error.set('No encontramos este catálogo público. Puede que el enlace no exista o que aún no esté publicado.');
    } finally {
      this.loading.set(false);
    }
  }

  inactiveWhatsAppUrl(): string | null {
    const raw = this.catalog()?.whatsAppNumber;
    if (!raw) 
      return null;
    const digits = raw.replace(/\D+/g, '');
    if (!digits) 
      return null;
    return `https://wa.me/${digits}?text=${encodeURIComponent('Hola, vi su catálogo digital y me gustaría hacer una consulta.')}`;
  }

  ngOnDestroy(): void {
    this.paramSub?.unsubscribe();
    Object.values(this.imageUrls()).forEach(url => URL.revokeObjectURL(url));
    if (this.logoUrl()) URL.revokeObjectURL(this.logoUrl()!);
  }

  exitCatalogRoute(): string[] {
    if (this.isReadOnlyPreview()) {
      return ['/app'];
    }
    if (this.auth.isAuthenticated()) {
      if (!this.api.hasRoleModule('CATALOGS')) {
        return ['/app'];
      }
      const editorId = this.editorCatalogId()
        || sessionStorage.getItem('catalogosqr.last-editor-catalog-id')
        || localStorage.getItem('catalogosqr.last-editor-catalog-id');
      if (editorId) {
        return ['/app/catalogs', editorId];
      }
      return ['/app/catalogs'];
    }
    return ['/'];
  }

  nonEmptyCategories() {
    const catalog = this.catalog();
    if (!catalog) return [];
    const categoriesWithProducts = new Set(catalog.products.map(p => p.categoryId));
    return catalog.categories.filter(c => categoriesWithProducts.has(c.id));
  }

  visibleProducts() {
    const catalog = this.catalog();
    if (!catalog) return [];
    const categoryId = this.selectedCategory();
    if (categoryId !== null && !catalog.products.some(p => p.categoryId === categoryId)) {
      this.selectedCategory.set(null);
      return catalog.products;
    }
    return catalog.products.filter(product => categoryId === null || product.categoryId === categoryId);
  }

  imageUrl(id: string): string | null { return this.imageUrls()[id] ?? null; }
  logoImageUrl(id?: string | null): string | null { return this.logoUrl() ?? null; }

  private loadImageBlobs(catalog: PublicCatalog): void {
    const imageIds = [...new Set(catalog.products.flatMap(p => p.imageIds))];
    const current = this.imageUrls();
    const missing = imageIds.filter(id => !current[id]);

    missing.forEach(id => {
      this.api.imageBlob(id).then(blob => {
        const url = URL.createObjectURL(blob);
        this.imageUrls.update(prev => ({ ...prev, [id]: url }));
      }).catch(() => {
        /* Si falla la descarga del blob, se mantiene el placeholder */
      });
    });

    if (catalog.design?.logoId && !this.logoUrl()) {
      this.api.fetchLogoDataUrl(catalog.design.logoId).then(dataUrl => {
        if (dataUrl) this.logoUrl.set(dataUrl);
      }).catch(() => {});
    }
  }
  downloadPdf(): void {
    const catalog = this.catalog();
    if (catalog) {
      globalThis.document.title = `Catálogo · ${catalog.businessName || catalog.catalogName}`;
    }
    const previousCategory = this.selectedCategory();
    this.selectedCategory.set(null);
    globalThis.setTimeout(() => {
      globalThis.window.print();
      globalThis.setTimeout(() => {
        if (previousCategory !== null) {
          this.selectedCategory.set(previousCategory);
        }
      }, 500);
    }, 100);
  }

  printCatalog(): void {
    this.downloadPdf();
  }
  catalogBackgroundImage(code: string): string | null { return catalogBackgroundImage(code); }
  isOutsideOperatingHours(): boolean {
    const status = this.catalog()?.operatingStatus;
    return Boolean(status?.isEnforced && !status.isOpenNow);
  }
  cartCount(): number { return Object.values(this.cart()).reduce((sum, quantity) => sum + quantity, 0); }
  cartItems() {
    const catalog = this.catalog();
    if (!catalog) return [];
    return catalog.products.flatMap(product => {
      const quantity = this.cart()[product.id] ?? 0;
      return quantity > 0 ? [{ ...product, quantity, lineTotal: product.price * quantity }] : [];
    });
  }
  isDeliveryFeeIncluded(): boolean {
    return Boolean(this.catalog()?.deliveryTariff?.includeDeliveryFeeInOrders);
  }
  isAutoDeliveryTariff(): boolean {
    const t = this.catalog()?.deliveryTariff;
    return Boolean(t?.includeDeliveryFeeInOrders && t?.autoCalculateDeliveryFee);
  }
  isFixedDeliveryTariff(): boolean {
    const t = this.catalog()?.deliveryTariff;
    return Boolean(t?.includeDeliveryFeeInOrders && !t?.autoCalculateDeliveryFee);
  }
  availableFulfillmentOptions(): { value: OrderFulfillmentType; label: string }[] {
    const t = this.catalog()?.deliveryTariff;
    const allowDelivery = t?.allowDelivery ?? true;
    const allowPickup = t?.allowPickup ?? true;
    const allowDineIn = t?.allowDineIn ?? true;
    const opts: { value: OrderFulfillmentType; label: string }[] = [];
    if (allowDelivery) opts.push({ value: 0, label: 'Entrega a domicilio' });
    if (allowPickup) opts.push({ value: 1, label: 'Recoger en el negocio' });
    if (allowDineIn) opts.push({ value: 2, label: 'Consumo en el local' });
    return opts;
  }

  private defaultFulfillmentType(): OrderFulfillmentType | null {
    const opts = this.availableFulfillmentOptions();
    return opts.length === 1 ? opts[0].value : null;
  }

  deliveryDistanceKm(): number | null {
    if (this.fulfillmentType !== 0 || !this.isAutoDeliveryTariff()) return null;
    const t = this.catalog()?.deliveryTariff;
    const cLat = this.customerLatitude();
    const cLng = this.customerLongitude();
    if (t?.businessLatitude == null || t?.businessLongitude == null || cLat == null || cLng == null) return null;
    const km = this.calculateHaversineKm(t.businessLatitude, t.businessLongitude, cLat, cLng);
    return Math.round(km * 100) / 100;
  }
  deliveryFeeAmount(): number {
    if (this.fulfillmentType !== 0) return 0;
    const t = this.catalog()?.deliveryTariff;
    if (!t?.includeDeliveryFeeInOrders) return 0;
    const baseFee = Math.max(0, Number(t.deliveryBaseFee ?? 0));
    if (!t.autoCalculateDeliveryFee) {
      return Math.round(baseFee * 100) / 100;
    }
    const km = this.deliveryDistanceKm();
    if (km === null) return 0;
    const perKm = Math.max(0, Number(t.deliveryFeePerKm ?? 0));
    return Math.round((baseFee + km * perKm) * 100) / 100;
  }
  private calculateHaversineKm(lat1: number, lon1: number, lat2: number, lon2: number): number {
    const R = 6371.0;
    const toRad = (deg: number) => deg * Math.PI / 180.0;
    const dLat = toRad(lat2 - lat1);
    const dLon = toRad(lon2 - lon1);
    const a = Math.sin(dLat / 2) ** 2
      + Math.cos(toRad(lat1)) * Math.cos(toRad(lat2)) * Math.sin(dLon / 2) ** 2;
    const c = 2 * Math.atan2(Math.sqrt(a), Math.sqrt(1 - a));
    return R * c;
  }
  itemsSubtotal(): number { return this.cartItems().reduce((sum, item) => sum + item.lineTotal, 0); }
  subtotal(): number { return Math.round((this.itemsSubtotal() + this.deliveryFeeAmount()) * 100) / 100; }
  subtotalNet(): number { return Math.round((this.subtotal() / 1.16) * 100) / 100; }
  taxAmount(): number { return Math.round((this.subtotal() - this.subtotalNet()) * 100) / 100; }
  productImage(product: PublicProductSummary): string { return this.selectedImages()[product.id] || product.imageIds[0] || ''; }
  discountPercent(product: PublicProductSummary): number {
    if (product.regularPrice == null || product.regularPrice <= 0 || product.regularPrice <= product.price) return 0;
    return Math.round(((product.regularPrice - product.price) / product.regularPrice) * 100);
  }
  selectProductImage(productId: string, imageId: string): void { this.selectedImages.update(current => ({ ...current, [productId]: imageId })); }
  openImage(product: PublicProductSummary, imageId: string): void {
    const ids = product.imageIds?.length ? product.imageIds : (imageId ? [imageId] : []);
    if (!ids.length) return;
    const idx = Math.max(0, ids.indexOf(imageId));
    this.lightbox.set({ imageIds: ids, index: idx, productName: product.name });
  }
  closeImage(): void { this.lightbox.set(null); }
  prevLightboxImage(): void {
    this.lightbox.update(lb => lb && lb.imageIds.length > 1
      ? { ...lb, index: (lb.index - 1 + lb.imageIds.length) % lb.imageIds.length }
      : lb);
  }
  nextLightboxImage(): void {
    this.lightbox.update(lb => lb && lb.imageIds.length > 1
      ? { ...lb, index: (lb.index + 1) % lb.imageIds.length }
      : lb);
  }
  @HostListener('window:keydown', ['$event'])
  onKeydown(event: KeyboardEvent): void {
    if (!this.lightbox()) return;
    if (event.key === 'Escape') this.closeImage();
    else if (event.key === 'ArrowLeft') this.prevLightboxImage();
    else if (event.key === 'ArrowRight') this.nextLightboxImage();
  }

  addProduct(productId: string): void {
    if (this.receipt()) return;
    this.cart.update(current => ({ ...current, [productId]: (current[productId] ?? 0) + 1 }));
    this.orderError.set('');
  }

  addProductAndOpenCart(productId: string): void {
    if (this.receipt() || this.isOutsideOperatingHours()) return;
    this.addProduct(productId);
    this.cartOpen.set(true);
    globalThis.setTimeout(() => this.orderDialog?.nativeElement.showModal(), 0);
  }

  openCart(): void {
    if (this.receipt() || this.cartCount() === 0 || this.isOutsideOperatingHours()) return;
    this.cartOpen.set(true);
    globalThis.setTimeout(() => this.orderDialog?.nativeElement.showModal(), 0);
  }

  changeQuantity(productId: string, delta: number): void {
    if (this.receipt()) return;
    this.cart.update(current => {
      const quantity = (current[productId] ?? 0) + delta;
      const updated = { ...current };
      if (quantity <= 0) { delete updated[productId]; this.productNotes.update(notes => { const next = { ...notes }; delete next[productId]; return next; }); } else updated[productId] = quantity;
      return updated;
    });
  }
  updateProductNote(productId: string, note: string): void { this.productNotes.update(current => ({ ...current, [productId]: note })); }

  openProductNoteModal(product: PublicProductSummary, event: Event): void {
    event.stopPropagation();
    this.noteDraft = this.productNotes()[product.id] ?? '';
    this.editingNoteProduct.set({ id: product.id, name: product.name });
  }

  closeProductNoteModal(): void {
    this.editingNoteProduct.set(null);
    this.noteDraft = '';
  }

  saveProductNoteModal(): void {
    const target = this.editingNoteProduct();
    if (!target) return;
    this.updateProductNote(target.id, this.noteDraft.trim());
    this.closeProductNoteModal();
  }

  requestOrderConfirmation(): void {
    if (!this.validateOrderDetails()) return;
    this.orderConfirmDialog?.nativeElement.showModal();
  }

  async submitOrder(): Promise<void> {
    const catalog = this.catalog();
    if (!catalog?.ordersEnabled || this.receipt() || this.cartCount() === 0 || this.submitting() || !this.validateOrderDetails()) return;

    const whatsappNumber = catalog.whatsAppNumber?.replace(/\D/g, '') ?? '';
    const isMobile = /Android|iPhone|iPad|iPod|Mobile/i.test(navigator.userAgent) || window.matchMedia('(pointer: coarse)').matches;
    const chatWindow = whatsappNumber && !isMobile ? window.open('about:blank', '_blank') : null;
    this.orderConfirmDialog?.nativeElement.close();
    this.orderDialog?.nativeElement.close();
    this.submitting.set(true);
    this.orderError.set('');
    this.whatsappFallbackUrl.set('');
    try {
      const payload = {
        customerName: this.customerName.trim(),
        customerPhone: this.customerPhone.trim(),
        fulfillmentType: this.fulfillmentType!,
        deliveryAddress: this.fulfillmentType === 0 && this.deliveryAddress.trim() ? this.deliveryAddress.trim() : null,
        deliveryFee: 0,
        customerLatitude: this.fulfillmentType === 0 ? this.customerLatitude() : null,
        customerLongitude: this.fulfillmentType === 0 ? this.customerLongitude() : null,
        tableNumber: this.fulfillmentType === 2 ? this.tableNumber.trim() : null,
        notes: this.notes.trim() || null,
        items: this.cartItems().map(item => ({ productId: item.id, quantity: item.quantity, customerNote: this.productNotes()[item.id]?.trim() || null })),
      };
      const result = await this.api.createPublicOrder(catalog.slug, payload, this.idempotencyKey);
      const itemsSnapshot = this.cartItems().map(item => ({
        name: item.name,
        quantity: item.quantity,
        unitPrice: item.price,
        lineTotal: item.lineTotal,
        customerNote: this.productNotes()[item.id]?.trim() || null,
      }));
      const fulfillmentText = this.fulfillmentType === 0 ? 'Entrega a domicilio' : this.fulfillmentType === 1 ? 'Recoger en el negocio' : 'Consumo en el local';
      const logoUrl = this.logoUrl() || (catalog.design?.logoId ? this.api.designLogoUrl(catalog.design.logoId) : null);
      this.lastSubmittedTicket.set({
        businessName: catalog.design?.brandName || catalog.businessName,
        whatsAppNumber: catalog.whatsAppNumber,
        logoUrl,
        primaryColor: catalog.design?.primaryColor || '#0d8a5b',
        catalogUrl: `${window.location.host}/${catalog.slug}`,
        orderNumber: result.orderNumber,
        placedAt: new Date(result.placedAtUtc || Date.now()),
        status: 'Pendiente de confirmación',
        customerName: payload.customerName,
        customerPhone: payload.customerPhone,
        fulfillmentType: fulfillmentText,
        tableNumber: payload.tableNumber,
        deliveryAddress: payload.deliveryAddress,
        notes: payload.notes,
        currency: result.currency,
        subtotal: result.subtotal,
        deliveryFee: result.deliveryFee ?? payload.deliveryFee,
        paymentMethod: 'Efectivo',
        items: itemsSnapshot,
      });
      this.receipt.set(result);
      this.cart.set({});
      this.productNotes.set({});
      this.cartOpen.set(false);
      this.idempotencyKey = crypto.randomUUID();
      if (whatsappNumber) {
        const effectiveFee = result.deliveryFee ?? 0;
        const distanceText = result.deliveryDistanceKm != null ? ` (~${result.deliveryDistanceKm} km)` : '';
        const fulfillment = this.fulfillmentType === 0
          ? (this.deliveryAddress.trim() ? `Entrega a domicilio: ${this.deliveryAddress.trim()}` : 'Entrega a domicilio (tarifa base)')
          : this.fulfillmentType === 1 ? 'Recoleccion' : `Consumo en el negocio, mesa ${this.tableNumber.trim()}`;
        const lines = payload.items.map(item => {
          const product = catalog.products.find(candidate => candidate.id === item.productId);
          return `- ${item.quantity} x ${product?.name ?? 'Producto'}`;
        });
        const message = [
          `Hola, envio una solicitud de pedido para ${catalog.businessName}.`,
          `Folio: ${result.orderNumber}`,
          `Cliente: ${payload.customerName}`,
          `Telefono o WhatsApp: ${payload.customerPhone}`,
          `Modalidad: ${fulfillment}`,
          ...lines,
          effectiveFee > 0 ? `Costo de entrega a domicilio${distanceText}: ${effectiveFee.toLocaleString('es-MX', { style: 'currency', currency: result.currency })}` : '',
          `Total: ${result.subtotal.toLocaleString('es-MX', { style: 'currency', currency: result.currency })}`,
          payload.notes ? `Nota: ${payload.notes}` : '',
          'El pedido esta pendiente de confirmacion del negocio.',
        ].filter(Boolean).join('\n');
        const url = `https://wa.me/${whatsappNumber}?text=${encodeURIComponent(message)}`;
        this.whatsappFallbackUrl.set(url);
        this.whatsappLaunched.set(false);
        if (isMobile) {
          // En móvil nunca redirigimos la pestaña actual del catálogo (evita el bucle al regresar desde WhatsApp).
          // Mostramos el modal de pedido registrado con el botón directo de WhatsApp (gesto de usuario real con target="_blank").
          this.orderSentModalOpen.set(true);
        } else if (chatWindow && !chatWindow.closed) {
          chatWindow.opener = null;
          chatWindow.location.href = url;
          this.whatsappLaunched.set(true);
        } else {
          this.orderSentModalOpen.set(true);
        }
      } else if (chatWindow) {
        chatWindow.close();
      }
    } catch {
      chatWindow?.close();
      this.orderError.set('No fue posible registrar el pedido. Revisa tu conexion e intentalo de nuevo.');
    } finally {
      this.submitting.set(false);
    }
  }

  markWhatsAppLaunched(): void {
    this.whatsappLaunched.set(true);
  }

  closeOrderSentModal(): void {
    this.orderSentModalOpen.set(false);
  }

  async startNewOrder(): Promise<void> {
    const slug = this.catalog()?.slug;
    if (!slug || this.reloadingCatalog()) return;
    this.reloadingCatalog.set(true);
    this.orderError.set('');
    try {
      const refreshed = await this.api.publicCatalog(slug);
      this.catalog.set(refreshed);
      this.loadImageBlobs(refreshed);
      this.selectedCategory.set(null);
      this.cart.set({});
      this.productNotes.set({});
      this.cartOpen.set(false);
      this.receipt.set(null);
      this.orderSentModalOpen.set(false);
      this.whatsappLaunched.set(false);
      this.lastSubmittedTicket.set(null);
      this.whatsappFallbackUrl.set('');
      this.customerName = '';
      this.customerPhone = '';
      this.fulfillmentType = this.defaultFulfillmentType();
      this.deliveryAddress = '';
      this.customerLatitude.set(null);
      this.customerLongitude.set(null);
      this.tableNumber = '';
      this.notes = '';
      this.idempotencyKey = crypto.randomUUID();
    } catch {
      this.orderError.set('No pudimos recargar el catalogo. Revisa tu conexion e intentalo de nuevo.');
    } finally {
      this.reloadingCatalog.set(false);
    }
  }

  private validateOrderDetails(): boolean {
    const catalog = this.catalog();
    if (!catalog?.ordersEnabled || this.receipt() || this.cartCount() === 0 || this.submitting()) return false;
    if (!this.customerName.trim() || !this.customerPhone.trim()) {
      this.orderError.set('Ingresa el nombre y el telefono o WhatsApp del cliente.');
      return false;
    }
    if (this.fulfillmentType === null) {
      this.orderError.set('Selecciona una forma de entrega.');
      return false;
    }
    if (this.fulfillmentType === 0) {
      if (!this.deliveryAddress.trim()) {
        this.orderError.set('Ingresa la direccion para la entrega a domicilio.');
        return false;
      }
      if (this.isAutoDeliveryTariff() && (this.customerLatitude() === null || this.customerLongitude() === null)) {
        this.orderError.set('Selecciona tu ubicación en el mapa (botón 📍 Buscar) para calcular la distancia y la tarifa de entrega.');
        return false;
      }
    }
    if (this.fulfillmentType === 2 && !this.tableNumber.trim()) {
      this.orderError.set('Ingresa el numero de mesa.');
      return false;
    }
    this.orderError.set('');
    return true;
  }

  directWhatsAppUrl(): string | null {
    const raw = this.catalog()?.whatsAppNumber?.replace(/\D/g, '');
    return raw ? `https://wa.me/${raw}` : null;
  }

  formatSocialUrl(network: 'facebook' | 'instagram' | 'twitter', value?: string | null): string | null {
    if (!value || !value.trim()) return null;
    const v = value.trim();
    if (v.startsWith('http://') || v.startsWith('https://')) return v;
    const clean = v.replace(/^@/, '');
    switch (network) {
      case 'facebook':
        return clean.includes('facebook.com') ? `https://${clean}` : `https://facebook.com/${clean}`;
      case 'instagram':
        return clean.includes('instagram.com') ? `https://${clean}` : `https://instagram.com/${clean}`;
      case 'twitter':
        return clean.includes('x.com') || clean.includes('twitter.com') ? `https://${clean}` : `https://x.com/${clean}`;
    }
  }

  formatSocialHandle(network: 'facebook' | 'instagram' | 'twitter', value?: string | null): string {
    if (!value) return '';
    let v = value.trim().replace(/^https?:\/\//i, '').replace(/^www\./i, '');
    v = v.replace(/^(facebook\.com|instagram\.com|x\.com|twitter\.com)\/?/i, '');
    if (!v.startsWith('@') && network !== 'facebook') return `@${v}`;
    return v;
  }

  buildDraftThermalData(): ThermalPrintData | null {
    const catalog = this.catalog();
    const items = this.cartItems();
    if (!catalog || items.length === 0) return null;
    const fulfillmentText = this.fulfillmentType === 0 ? 'Entrega a domicilio' : this.fulfillmentType === 1 ? 'Recolección' : 'Consumo en el negocio';
    const logoUrl = this.logoUrl() || (catalog.design?.logoId ? this.api.designLogoUrl(catalog.design.logoId) : null);
    return {
      businessName: catalog.design?.brandName || catalog.businessName,
      whatsAppNumber: catalog.whatsAppNumber,
      logoUrl,
      primaryColor: catalog.design?.primaryColor || '#0d8a5b',
      catalogUrl: `${window.location.host}/${catalog.slug}`,
      orderNumber: 'PREVIA',
      placedAt: new Date(),
      status: 'Por confirmar',
      customerName: this.customerName.trim() || 'Cliente en mostrador',
      customerPhone: this.customerPhone.trim() || '-',
      fulfillmentType: fulfillmentText,
      tableNumber: this.fulfillmentType === 2 ? this.tableNumber.trim() : null,
      deliveryAddress: this.fulfillmentType === 0 ? this.deliveryAddress.trim() : null,
      notes: this.notes.trim() || null,
      currency: items[0]?.currency || 'MXN',
      subtotal: this.subtotal(),
      deliveryFee: this.deliveryFeeAmount(),
      paymentMethod: 'Efectivo',
      items: items.map(item => ({
        name: item.name,
        quantity: item.quantity,
        unitPrice: item.price,
        lineTotal: item.lineTotal,
        customerNote: this.productNotes()[item.id]?.trim() || null,
      })),
    };
  }

  printDraftComanda(): void {
    const data = this.buildDraftThermalData();
    if (!data) return;
    printComanda(data);
  }

  printDraftTicket(): void {
    const data = this.buildDraftThermalData();
    if (!data) return;
    printTicket(data);
  }

  printReceiptComanda(): void {
    const data = this.lastSubmittedTicket();
    if (!data) return;
    printComanda(data);
  }

  printReceiptTicket(): void {
    const data = this.lastSubmittedTicket();
    if (!data) return;
    printTicket(data);
  }

  // --- Interactive OpenStreetMap / Leaflet Address Picker ---
  async openMapModal(): Promise<void> {
    this.mapError.set('');
    this.mapResults.set([]);
    this.mapSelectedAddress.set(this.deliveryAddress.trim());
    this.mapSearchQuery = this.deliveryAddress.trim();
    this.mapOpen.set(true);
    this.mapLoading.set(true);

    globalThis.setTimeout(async () => {
      try {
        this.mapDialog?.nativeElement.showModal();
        const L = await this.loadLeaflet();
        await this.initLeafletMap(L);
      } catch {
        this.mapError.set('No se pudo cargar el mapa interactivo. Puedes escribir tu dirección manualmente.');
      } finally {
        this.mapLoading.set(false);
      }
    }, 0);
  }

  closeMapModal(): void {
    this.mapDialog?.nativeElement.close();
    this.mapOpen.set(false);
  }

  confirmMapAddress(): void {
    const selected = this.mapSelectedAddress().trim();
    if (selected) {
      this.deliveryAddress = selected;
    }
    const lat = this.mapDraftLat();
    const lng = this.mapDraftLng();
    if (lat !== null && lng !== null) {
      this.customerLatitude.set(Math.round(lat * 1_000_000) / 1_000_000);
      this.customerLongitude.set(Math.round(lng * 1_000_000) / 1_000_000);
    }
    this.orderError.set('');
    this.closeMapModal();
  }

  async searchMapAddress(): Promise<void> {
    const q = this.mapSearchQuery.trim();
    if (!q) return;
    this.mapSearching.set(true);
    this.mapError.set('');
    try {
      const res = await fetch(`https://nominatim.openstreetmap.org/search?format=json&limit=5&addressdetails=1&accept-language=es&q=${encodeURIComponent(q)}`);
      if (!res.ok) throw new Error('search failed');
      const results = await res.json() as { display_name: string; lat: string; lon: string }[];
      this.mapResults.set(results);
      if (results.length === 0) {
        this.mapError.set('No encontramos resultados para esa búsqueda. Intenta con calle, colonia y ciudad.');
      } else {
        this.selectMapResult(results[0]);
      }
    } catch {
      this.mapError.set('No se pudo consultar el servicio de búsqueda de direcciones.');
    } finally {
      this.mapSearching.set(false);
    }
  }

  selectMapResult(item: { display_name: string; lat: string; lon: string }): void {
    const lat = parseFloat(item.lat);
    const lon = parseFloat(item.lon);
    this.mapSelectedAddress.set(item.display_name);
    if (!Number.isNaN(lat) && !Number.isNaN(lon)) {
      this.mapDraftLat.set(lat);
      this.mapDraftLng.set(lon);
      if (this.leafletMap && this.leafletMarker) {
        this.leafletMap.setView([lat, lon], 16);
        this.leafletMarker.setLatLng([lat, lon]);
      }
    }
  }

  useCurrentLocation(silent = false): void {
    if (!navigator.geolocation) {
      if (!silent) this.mapError.set('Tu navegador no soporta geolocalización.');
      return;
    }
    this.mapSearching.set(true);
    if (!silent) this.mapError.set('');
    navigator.geolocation.getCurrentPosition(
      async pos => {
        const { latitude, longitude } = pos.coords;
        this.mapDraftLat.set(latitude);
        this.mapDraftLng.set(longitude);
        if (this.leafletMap && this.leafletMarker) {
          this.leafletMap.setView([latitude, longitude], 16);
          this.leafletMarker.setLatLng([latitude, longitude]);
        }
        await this.reverseGeocode(latitude, longitude);
        this.mapSearching.set(false);
      },
      () => {
        if (!silent) this.mapError.set('No se pudo obtener tu ubicación actual. Verifica los permisos del navegador.');
        this.mapSearching.set(false);
      },
      { enableHighAccuracy: true, timeout: 10000 }
    );
  }

  private async reverseGeocode(lat: number, lon: number): Promise<void> {
    try {
      const res = await fetch(`https://nominatim.openstreetmap.org/reverse?format=json&accept-language=es&lat=${lat}&lon=${lon}`);
      if (!res.ok) return;
      const data = await res.json() as { display_name?: string };
      if (data.display_name) {
        this.mapSelectedAddress.set(data.display_name);
      }
    } catch {
      // Silencioso; el usuario puede editar manualmente
    }
  }

  private loadLeaflet(): Promise<any> {
    if ((globalThis as any).L) return Promise.resolve((globalThis as any).L);
    if (PublicCatalogPage.leafletLoader) return PublicCatalogPage.leafletLoader;

    PublicCatalogPage.leafletLoader = new Promise((resolve, reject) => {
      if (!document.getElementById('leaflet-css')) {
        const link = document.createElement('link');
        link.id = 'leaflet-css';
        link.rel = 'stylesheet';
        link.href = 'https://unpkg.com/leaflet@1.9.4/dist/leaflet.css';
        document.head.appendChild(link);
      }
      const script = document.createElement('script');
      script.src = 'https://unpkg.com/leaflet@1.9.4/dist/leaflet.js';
      script.async = true;
      script.onload = () => resolve((globalThis as any).L);
      script.onerror = () => reject(new Error('Leaflet failed to load'));
      document.head.appendChild(script);
    });
    return PublicCatalogPage.leafletLoader;
  }

  private async initLeafletMap(L: any): Promise<void> {
    const container = this.mapContainer?.nativeElement;
    if (!container) return;

    if (this.leafletMap) {
      this.leafletMap.remove();
      this.leafletMap = null;
      this.leafletMarker = null;
    }

    const t = this.catalog()?.deliveryTariff;
    const defaultLat = this.customerLatitude() ?? t?.businessLatitude ?? 19.4326;
    const defaultLon = this.customerLongitude() ?? t?.businessLongitude ?? -99.1332;
    this.leafletMap = L.map(container).setView([defaultLat, defaultLon], 13);
    L.tileLayer('https://{s}.tile.openstreetmap.org/{z}/{x}/{y}.png', {
      maxZoom: 19,
      attribution: '&copy; OpenStreetMap'
    }).addTo(this.leafletMap);

    this.leafletMarker = L.marker([defaultLat, defaultLon], { draggable: true }).addTo(this.leafletMap);
    this.mapDraftLat.set(defaultLat);
    this.mapDraftLng.set(defaultLon);

    this.leafletMap.on('click', (e: any) => {
      const { lat, lng } = e.latlng;
      this.leafletMarker.setLatLng([lat, lng]);
      this.mapDraftLat.set(lat);
      this.mapDraftLng.set(lng);
      void this.reverseGeocode(lat, lng);
    });

    this.leafletMarker.on('dragend', () => {
      const pos = this.leafletMarker.getLatLng();
      this.mapDraftLat.set(pos.lat);
      this.mapDraftLng.set(pos.lng);
      void this.reverseGeocode(pos.lat, pos.lng);
    });

    globalThis.setTimeout(() => this.leafletMap?.invalidateSize(), 120);

    if (this.mapSearchQuery.trim()) {
      await this.searchMapAddress();
    } else {
      this.useCurrentLocation(true);
    }
  }
}
