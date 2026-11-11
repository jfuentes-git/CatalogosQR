import { Component, ElementRef, OnInit, ViewChild, signal } from '@angular/core';
import { CurrencyPipe, Location } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { ApiService } from '../core/api.service';
import { OrderFulfillmentType, PublicCatalog, PublicOrderReceipt } from '../core/contracts';
import { catalogBackgroundImage } from '../core/catalog-backgrounds';

@Component({
  selector: 'app-public-catalog-page', standalone: true, imports: [CurrencyPipe, FormsModule, RouterLink],
  templateUrl: './public-catalog-page.html', styleUrl: './public-catalog-page.css',
})
export class PublicCatalogPage implements OnInit {
  readonly catalog = signal<PublicCatalog | null>(null);
  readonly loading = signal(true);
  readonly error = signal('');
  readonly selectedCategory = signal<string | null>(null);
  readonly cart = signal<Record<string, number>>({});
  readonly cartOpen = signal(false);
  readonly submitting = signal(false);
  readonly orderError = signal('');
  readonly receipt = signal<PublicOrderReceipt | null>(null);
  readonly whatsappFallbackUrl = signal('');
  readonly reloadingCatalog = signal(false);
  readonly editorCatalogId = signal<string | null>(null);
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

  addProduct(productId: string): void {
    if (this.receipt()) return;
    this.cart.update(current => ({ ...current, [productId]: (current[productId] ?? 0) + 1 }));
    this.orderError.set('');
  }

  addProductAndOpenCart(productId: string): void {
    if (this.receipt()) return;
    this.addProduct(productId);
    this.cartOpen.set(true);
    globalThis.setTimeout(() => globalThis.document.getElementById('order-panel')?.scrollIntoView({ behavior: 'smooth', block: 'start' }), 0);
  }

  changeQuantity(productId: string, delta: number): void {
    if (this.receipt()) return;
    this.cart.update(current => {
      const quantity = (current[productId] ?? 0) + delta;
      const updated = { ...current };
      if (quantity <= 0) delete updated[productId]; else updated[productId] = quantity;
      return updated;
    });
  }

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
        items: this.cartItems().map(item => ({ productId: item.id, quantity: item.quantity })),
      };
      const result = await this.api.createPublicOrder(catalog.slug, payload, this.idempotencyKey);
      this.receipt.set(result);
      this.cart.set({});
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
