import { Component, ElementRef, OnInit, ViewChild, signal } from '@angular/core';
import { CurrencyPipe, Location } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { ApiService } from '../core/api.service';
import { OrderFulfillmentType, PublicCatalog, PublicOrderReceipt, PublicProductSummary } from '../core/contracts';
import { catalogBackgroundImage } from '../core/catalog-backgrounds';

@Component({
  selector: 'app-public-catalog-page', standalone: true, imports: [CurrencyPipe, FormsModule, RouterLink],
  templateUrl: './public-catalog-page.html', styleUrl: './public-catalog-page.css',
})
export class PublicCatalogPage implements OnInit {
  readonly catalog = signal<PublicCatalog | null>(null);
  readonly loading = signal(true);
  readonly error = signal('');
  readonly printError = signal('');
  readonly printPreparing = signal(false);
  readonly selectedCategory = signal<string | null>(null);
  readonly cart = signal<Record<string, number>>({});
  readonly productNotes = signal<Record<string, string>>({});
  readonly enlargedImage = signal<string | null>(null);
  readonly selectedImages = signal<Record<string, string>>({});
  readonly cartOpen = signal(false);
  readonly submitting = signal(false);
  readonly orderError = signal('');
  readonly receipt = signal<PublicOrderReceipt | null>(null);
  readonly whatsappFallbackUrl = signal('');
  readonly reloadingCatalog = signal(false);
  readonly editorCatalogId = signal<string | null>(null);
  @ViewChild('orderDialog') private orderDialog?: ElementRef<HTMLDialogElement>;
  @ViewChild('orderConfirmDialog') private orderConfirmDialog?: ElementRef<HTMLDialogElement>;

  customerName = '';
  customerPhone = '';
  fulfillmentType: OrderFulfillmentType = 0;
  deliveryAddress = '';
  tableNumber = '';
  notes = '';
  private idempotencyKey = crypto.randomUUID();

  constructor(private route: ActivatedRoute, private location: Location, public api: ApiService) {}

  async ngOnInit(): Promise<void> {
    const navigationState = this.location.getState() as { catalogEditorId?: unknown };
    if (typeof navigationState.catalogEditorId === 'string' && /^[0-9a-f]{8}-[0-9a-f]{4}-[1-8][0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$/i.test(navigationState.catalogEditorId)) {
      this.editorCatalogId.set(navigationState.catalogEditorId);
    }
    try {
      this.catalog.set(await this.api.publicCatalog(this.route.snapshot.paramMap.get('slug') ?? ''));
    } catch {
      this.error.set('No encontramos este catálogo público. Puede que el enlace no exista o que aún no esté publicado.');
    } finally {
      this.loading.set(false);
    }
  }

  visibleProducts() {
    const catalog = this.catalog();
    const categoryId = this.selectedCategory();
    return catalog?.products.filter(product => categoryId === null || product.categoryId === categoryId) ?? [];
  }

  imageUrl(id: string): string { return this.api.imageUrl(id); }
  printCatalog(): void {
    this.printError.set('');
    const printTab = globalThis.window.open('', '_blank');
    if (printTab) printTab.opener = null;
    if (!printTab) {
      this.printError.set('El navegador bloqueó la pestaña de impresión. Permite ventanas emergentes para este sitio e inténtalo de nuevo.');
      return;
    }
    this.printPreparing.set(true);
    printTab.document.open();
    printTab.document.write('<!doctype html><html lang="es-MX"><head><meta charset="utf-8"><title>Preparando catálogo</title></head><body style="font:16px Arial,sans-serif;padding:24px;color:#36544e">Preparando el catálogo para imprimir…</body></html>');
    printTab.document.close();
    this.selectedCategory.set(null);
    void this.preparePrintTab(printTab);
  }

  private async preparePrintTab(printTab: Window): Promise<void> {
    try {
      await new Promise<void>(resolve => globalThis.window.requestAnimationFrame(() => globalThis.window.requestAnimationFrame(() => resolve())));
      const catalogElement = globalThis.document.querySelector<HTMLElement>('.public-page');
      if (!catalogElement) throw new Error('No se encontró el catálogo para imprimir.');

      const styleMarkup = Array.from(globalThis.document.head.querySelectorAll('style, link[rel="stylesheet"]'))
        .map(element => element.outerHTML).join('\n');
      const clone = catalogElement.cloneNode(true) as HTMLElement;
      clone.querySelectorAll('.print-catalog-button, .exit-catalog-button, .cart-trigger, .new-order-button, .product-order-actions, .order-panel, .order-sent-status, .order-error')
        .forEach(element => element.remove());
      const images = Array.from(clone.querySelectorAll<HTMLImageElement>('img'));
      images.forEach(image => { image.loading = 'eager'; image.decoding = 'async'; });

      printTab.document.open();
      printTab.document.write(`<!doctype html><html lang="es-MX"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1"><base href="${globalThis.window.location.origin}/"><title>Catálogo · ${this.catalog()?.businessName ?? ''}</title>${styleMarkup}<style>.print-load-notice{font:14px Arial,sans-serif;padding:12px;text-align:center;color:#36544e}.print-load-warning{color:#8a3d00;background:#fff3df}@media print{.print-load-notice:not(.print-load-warning){display:none}}</style></head><body><div class="print-load-notice" role="status">Cargando imágenes del catálogo…</div>${clone.outerHTML}</body></html>`);
      printTab.document.close();

      const printImages = Array.from(printTab.document.querySelectorAll<HTMLImageElement>('.public-page img'));
      const imageResults = await Promise.race([
        Promise.all(printImages.map(image => this.waitForImage(image, printTab))),
        new Promise<null>(resolve => globalThis.setTimeout(() => resolve(null), 15000)),
      ]);
      const failedImages = imageResults
        ? imageResults.filter(loaded => !loaded).length
        : printImages.filter(image => !image.complete || image.naturalWidth === 0).length;
      await Promise.race([
        printTab.document.fonts?.ready ?? Promise.resolve(),
        new Promise<void>(resolve => globalThis.setTimeout(resolve, 2000)),
      ]);
      const loadNotice = printTab.document.querySelector('.print-load-notice');
      if (failedImages > 0 && loadNotice) {
        loadNotice.textContent = `${failedImages} imagen(es) no respondieron. Puedes cerrar esta ventana e intentarlo de nuevo; se imprimirá el resto del catálogo.`;
        loadNotice.classList.add('print-load-warning');
      } else {
        loadNotice?.remove();
      }
      printTab.focus();
      globalThis.setTimeout(() => printTab.print(), 150);
    } catch {
      this.printError.set('No se pudo preparar el catálogo para imprimir. Revisa tu conexión e inténtalo de nuevo.');
      printTab.close();
    } finally {
      this.printPreparing.set(false);
    }
  }

  private async waitForImage(image: HTMLImageElement, printTab: Window): Promise<boolean> {
    const waitForLoad = async (): Promise<boolean> => {
      if (!image.complete) {
        await Promise.race([
          new Promise<void>(resolve => {
            image.addEventListener('load', () => resolve(), { once: true });
            image.addEventListener('error', () => resolve(), { once: true });
          }),
          new Promise<void>(resolve => globalThis.setTimeout(resolve, 10000)),
        ]);
      }
      if (!image.complete || image.naturalWidth === 0) return false;
      await image.decode().catch(() => undefined);
      return image.naturalWidth > 0;
    };

    if (!await waitForLoad()) {
      await new Promise<void>(resolve => globalThis.setTimeout(resolve, 400));
      const retryUrl = new URL(image.src, printTab.location.href);
      retryUrl.searchParams.set('printRetry', Date.now().toString());
      image.src = retryUrl.toString();
      image.loading = 'eager';
      return waitForLoad();
    }
    return true;
  }
  catalogBackgroundImage(code: string): string | null { return catalogBackgroundImage(code); }
  cartCount(): number { return Object.values(this.cart()).reduce((sum, quantity) => sum + quantity, 0); }
  cartItems() {
    const catalog = this.catalog();
    if (!catalog) return [];
    return catalog.products.flatMap(product => {
      const quantity = this.cart()[product.id] ?? 0;
      return quantity > 0 ? [{ ...product, quantity, lineTotal: product.price * quantity }] : [];
    });
  }
  subtotal(): number { return this.cartItems().reduce((sum, item) => sum + item.lineTotal, 0); }
  productImage(product: PublicProductSummary): string { return this.selectedImages()[product.id] || product.imageIds[0] || ''; }
  selectProductImage(productId: string, imageId: string): void { this.selectedImages.update(current => ({ ...current, [productId]: imageId })); }
  openImage(imageId: string): void { this.enlargedImage.set(imageId); }
  closeImage(): void { this.enlargedImage.set(null); }

  addProduct(productId: string): void {
    if (this.receipt()) return;
    this.cart.update(current => ({ ...current, [productId]: (current[productId] ?? 0) + 1 }));
    this.orderError.set('');
  }

  addProductAndOpenCart(productId: string): void {
    if (this.receipt()) return;
    this.addProduct(productId);
    this.cartOpen.set(true);
    globalThis.setTimeout(() => this.orderDialog?.nativeElement.showModal(), 0);
  }

  openCart(): void {
    if (this.receipt() || this.cartCount() === 0) return;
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

  requestOrderConfirmation(): void {
    if (!this.validateOrderDetails()) return;
    this.orderConfirmDialog?.nativeElement.showModal();
  }

  async submitOrder(): Promise<void> {
    const catalog = this.catalog();
    if (!catalog?.ordersEnabled || this.receipt() || this.cartCount() === 0 || this.submitting() || !this.validateOrderDetails()) return;

    const whatsappNumber = catalog.whatsAppNumber?.replace(/\D/g, '') ?? '';
    const chatWindow = whatsappNumber ? window.open('about:blank', '_blank') : null;
    this.orderConfirmDialog?.nativeElement.close();
    this.orderDialog?.nativeElement.close();
    this.submitting.set(true);
    this.orderError.set('');
    this.whatsappFallbackUrl.set('');
    try {
      const payload = {
        customerName: this.customerName.trim(),
        customerPhone: this.customerPhone.trim(),
        fulfillmentType: this.fulfillmentType,
        deliveryAddress: this.fulfillmentType === 0 ? this.deliveryAddress.trim() : null,
        tableNumber: this.fulfillmentType === 2 ? this.tableNumber.trim() : null,
        notes: this.notes.trim() || null,
        items: this.cartItems().map(item => ({ productId: item.id, quantity: item.quantity, customerNote: this.productNotes()[item.id]?.trim() || null })),
      };
      const result = await this.api.createPublicOrder(catalog.slug, payload, this.idempotencyKey);
      this.receipt.set(result);
      this.cart.set({});
      this.productNotes.set({});
      this.cartOpen.set(false);
      this.idempotencyKey = crypto.randomUUID();
      if (whatsappNumber) {
        const fulfillment = this.fulfillmentType === 0 ? `Entrega a domicilio: ${this.deliveryAddress.trim()}`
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
          `Total: ${result.subtotal.toLocaleString('es-MX', { style: 'currency', currency: result.currency })}`,
          payload.notes ? `Nota: ${payload.notes}` : '',
          'El pedido esta pendiente de confirmacion del negocio.',
        ].filter(Boolean).join('\n');
        const url = `https://wa.me/${whatsappNumber}?text=${encodeURIComponent(message)}`;
        this.whatsappFallbackUrl.set(url);
        if (chatWindow) {
          chatWindow.opener = null;
          chatWindow.location.href = url;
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

  async startNewOrder(): Promise<void> {
    const slug = this.catalog()?.slug;
    if (!slug || this.reloadingCatalog()) return;
    this.reloadingCatalog.set(true);
    this.orderError.set('');
    try {
      this.catalog.set(await this.api.publicCatalog(slug));
      this.selectedCategory.set(null);
      this.cart.set({});
      this.productNotes.set({});
      this.cartOpen.set(false);
      this.receipt.set(null);
      this.whatsappFallbackUrl.set('');
      this.customerName = '';
      this.customerPhone = '';
      this.fulfillmentType = 0;
      this.deliveryAddress = '';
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
    if (this.fulfillmentType === 0 && !this.deliveryAddress.trim()) {
      this.orderError.set('Ingresa la direccion para la entrega a domicilio.');
      return false;
    }
    if (this.fulfillmentType === 2 && !this.tableNumber.trim()) {
      this.orderError.set('Ingresa el numero de mesa.');
      return false;
    }
    this.orderError.set('');
    return true;
  }
}
