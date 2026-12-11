import { Component, HostListener, OnDestroy, OnInit, computed, signal } from '@angular/core';
import { CurrencyPipe, DatePipe, DecimalPipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { environment } from '../../environments/environment';
import { ApiService } from '../core/api.service';
import { BusinessContactSummary, BusinessNotificationSummary, OrderItemSummary, OrderSummary } from '../core/contracts';
import { printComanda, printTicket, ThermalPrintData } from '../core/thermal-printer';

type OrderAction = 'accept' | 'reject' | 'prepare' | 'ready' | 'deliver' | 'cancel';

@Component({
  selector: 'app-orders-page', standalone: true, imports: [FormsModule, CurrencyPipe, DatePipe, DecimalPipe],
  templateUrl: './orders-page.html', styleUrl: './orders-page.css',
})
export class OrdersPage implements OnInit, OnDestroy {
  readonly orders = signal<OrderSummary[]>([]);
  readonly selectedOrderId = signal<string | null>(null);
  readonly notifications = signal<BusinessNotificationSummary[]>([]);
  readonly contact = signal<BusinessContactSummary | null>(null);
  readonly logoDataUrl = signal<string | null>(null);
  readonly productImageUrls = signal<Record<string, string>>({});
  readonly lightbox = signal<{ imageIds: string[]; index: number; productName: string } | null>(null);
  readonly cashierNoticeOrder = signal<OrderSummary | null>(null);
  readonly cancelConfirmModal = signal<{ order: OrderSummary; message: string; isPaid: boolean } | null>(null);
  readonly errorModal = signal<{ title: string; message: string } | null>(null);
  readonly loading = signal(true);
  readonly busyId = signal('');
  readonly error = signal('');
  readonly success = signal('');
  readonly filterQuery = signal('');
  readonly filterFulfillment = signal('');
  readonly filterStatus = signal('');
  readonly filterDate = signal('');
  readonly sortColumn = signal<'orderNumber' | 'customerName' | 'placedAtUtc' | 'fulfillmentType' | 'subtotal' | 'status'>('placedAtUtc');
  readonly sortDir = signal<'asc' | 'desc'>('desc');

  readonly hasActiveFilters = computed(() =>
    !!(this.filterQuery().trim() || this.filterFulfillment() || this.filterStatus() || this.filterDate())
  );

  readonly filteredOrders = computed(() => {
    const q = this.filterQuery().trim().toLowerCase();
    const fulfillment = this.filterFulfillment();
    const status = this.filterStatus();
    const dateStr = this.filterDate();
    const col = this.sortColumn();
    const dir = this.sortDir() === 'asc' ? 1 : -1;

    const list = this.orders().filter(order => {
      if (q) {
        const hay = `${order.orderNumber} ${order.customerName} ${order.customerPhone} ${order.tableNumber ?? ''}`.toLowerCase();
        if (!hay.includes(q)) return false;
      }
      if (fulfillment && order.fulfillmentType !== fulfillment) return false;
      if (status && order.status !== status) return false;
      if (dateStr) {
        const d = new Date(order.placedAtUtc);
        const localIso = `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
        if (localIso !== dateStr) return false;
      }
      return true;
    });

    return [...list].sort((a, b) => {
      let cmp = 0;
      switch (col) {
        case 'orderNumber': cmp = a.orderNumber.localeCompare(b.orderNumber, 'es'); break;
        case 'customerName': cmp = a.customerName.localeCompare(b.customerName, 'es'); break;
        case 'placedAtUtc': cmp = new Date(a.placedAtUtc).getTime() - new Date(b.placedAtUtc).getTime(); break;
        case 'fulfillmentType': cmp = this.fulfillmentLabel(a.fulfillmentType).localeCompare(this.fulfillmentLabel(b.fulfillmentType), 'es'); break;
        case 'subtotal': cmp = a.subtotal - b.subtotal; break;
        case 'status': cmp = this.statusLabel(a.status).localeCompare(this.statusLabel(b.status), 'es'); break;
      }
      return cmp * dir;
    });
  });

  toggleSort(col: 'orderNumber' | 'customerName' | 'placedAtUtc' | 'fulfillmentType' | 'subtotal' | 'status'): void {
    if (this.sortColumn() === col) {
      this.sortDir.update(d => d === 'asc' ? 'desc' : 'asc');
    } else {
      this.sortColumn.set(col);
      this.sortDir.set(col === 'placedAtUtc' || col === 'subtotal' ? 'desc' : 'asc');
    }
  }

  sortIndicator(col: string): string {
    if (this.sortColumn() !== col) return '⇅';
    return this.sortDir() === 'asc' ? '▲' : '▼';
  }

  clearFilters(): void {
    this.filterQuery.set('');
    this.filterFulfillment.set('');
    this.filterStatus.set('');
    this.filterDate.set('');
  }
  whatsAppNumber = '';
  statusNote = '';
  private refreshTimer?: ReturnType<typeof setInterval>;

  constructor(readonly api: ApiService, private readonly router: Router) {}

  async ngOnInit(): Promise<void> {
    await this.load();
    this.refreshTimer = setInterval(() => void this.load(false), 30000);
  }

  ngOnDestroy(): void {
    if (this.refreshTimer) clearInterval(this.refreshTimer);
    Object.values(this.productImageUrls()).forEach(url => URL.revokeObjectURL(url));
  }

  async load(showLoading = true): Promise<void> {
    if (showLoading) this.loading.set(true);
    this.error.set('');
    try {
      const results = await Promise.allSettled([this.api.orders(), this.api.orderNotifications(true), this.api.businessContact()]);
      if (results[0].status === 'fulfilled') {
        this.orders.set(results[0].value);
        const current = this.selectedOrder();
        if (current) void this.loadOrderItemImages(current);
      }
      else this.error.set('No se pudieron cargar los pedidos. Verifica que el módulo esté activo.');
      if (results[1].status === 'fulfilled') this.notifications.set(results[1].value);
      if (results[2].status === 'fulfilled') {
        const contactData = results[2].value;
        this.contact.set(contactData);
        this.whatsAppNumber = contactData.whatsAppNumber ?? '';
        if (contactData.logoUrl) {
          this.api.fetchLogoDataUrl(contactData.logoUrl).then(dataUrl => {
            if (dataUrl) this.logoDataUrl.set(dataUrl);
          }).catch(() => {});
        }
      }
    } finally { if (showLoading) this.loading.set(false); }
  }

  statusLabel(status: string): string {
    return ({ PendingConfirmation: 'Pendiente de confirmación', Accepted: 'Aceptado', Rejected: 'Rechazado',
      Preparing: 'En preparación', Ready: 'Listo', Delivered: 'Entregado', Canceled: 'Cancelado' } as Record<string, string>)[status] ?? status;
  }
  selectedOrder(): OrderSummary | null {
    const id = this.selectedOrderId();
    return id ? this.orders().find(order => order.id === id) ?? null : null;
  }
  openOrder(orderId: string): void {
    this.selectedOrderId.set(orderId);
    const found = this.orders().find(o => o.id === orderId);
    if (found) void this.loadOrderItemImages(found);
  }

  private async loadOrderItemImages(order: OrderSummary): Promise<void> {
    const existing = this.productImageUrls();
    const allIds = order.items.flatMap(i => {
      if (i.imageIds?.length) return i.imageIds;
      return i.primaryImageId ? [i.primaryImageId] : [];
    });
    const missingIds = [...new Set(allIds.filter(id => !!id && !existing[id]))];
    if (!missingIds.length) return;

    await Promise.all(missingIds.map(async id => {
      try {
        const blob = await this.api.imageBlob(id);
        const objectUrl = URL.createObjectURL(blob);
        this.productImageUrls.update(map => ({ ...map, [id]: objectUrl }));
      } catch {
        // Si falla una miniatura, se mantiene el placeholder.
      }
    }));
  }

  itemImageIds(item: OrderItemSummary): string[] {
    if (item.imageIds?.length) return item.imageIds;
    return item.primaryImageId ? [item.primaryImageId] : [];
  }

  openItemLightbox(item: OrderItemSummary): void {
    const ids = this.itemImageIds(item);
    if (!ids.length) return;
    this.lightbox.set({ imageIds: ids, index: 0, productName: item.productName });
  }

  closeLightbox(): void {
    this.lightbox.set(null);
  }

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
    if (this.cashierNoticeOrder() && event.key === 'Escape') {
      this.closeCashierNotice();
      return;
    }
    if (!this.lightbox()) return;
    if (event.key === 'Escape') this.closeLightbox();
    else if (event.key === 'ArrowLeft') this.prevLightboxImage();
    else if (event.key === 'ArrowRight') this.nextLightboxImage();
  }

  openCashierForOrder(order: OrderSummary): void {
    if (order.status !== 'Delivered' && order.status !== 'Rejected' && order.status !== 'Canceled') {
      this.cashierNoticeOrder.set(order);
      return;
    }
    const tab = order.paymentStatus === 'Paid' ? 'paid' : 'unpaid';
    void this.router.navigate(['/app/cashier'], { queryParams: { orderId: order.id, tab } });
  }

  closeCashierNotice(): void {
    this.cashierNoticeOrder.set(null);
  }

  confirmGoToCashier(): void {
    const order = this.cashierNoticeOrder();
    this.cashierNoticeOrder.set(null);
    if (!order) return;
    const tab = order.paymentStatus === 'Paid' ? 'paid' : 'unpaid';
    void this.router.navigate(['/app/cashier'], { queryParams: { orderId: order.id, tab } });
  }

  toThermalData(order: OrderSummary): ThermalPrintData {
    const contact = this.contact();
    const logoUrl = this.logoDataUrl() || (contact?.logoUrl ? (contact.logoUrl.startsWith('http') ? contact.logoUrl : `${environment.apiBaseUrl}${contact.logoUrl.startsWith('/') ? '' : '/'}${contact.logoUrl}`) : null);
    return {
      businessName: contact?.businessName || 'CatálogosQR',
      whatsAppNumber: contact?.whatsAppNumber,
      logoUrl,
      primaryColor: contact?.primaryColor || '#0d8a5b',
      catalogUrl: contact?.slug ? `${window.location.host}/${contact.slug}` : `${window.location.host}`,
      orderNumber: order.orderNumber,
      placedAt: order.placedAtUtc,
      status: this.statusLabel(order.status),
      customerName: order.customerName,
      customerPhone: order.customerPhone,
      fulfillmentType: order.fulfillmentType,
      tableNumber: order.tableNumber,
      deliveryAddress: order.deliveryAddress,
      notes: order.notes,
      currency: order.currency,
      subtotal: order.subtotal,
      deliveryFee: order.deliveryFee ?? 0,
      paymentMethod: 'Efectivo',
      items: order.items.map(i => ({
        name: i.productName,
        quantity: i.quantity,
        unitPrice: i.unitPrice,
        lineTotal: i.lineTotal,
        customerNote: i.customerNote,
      })),
    };
  }

  private async ensureLogoLoaded(): Promise<void> {
    const contact = this.contact();
    if (!this.logoDataUrl() && contact?.logoUrl) {
      try {
        const fetched = await this.api.fetchLogoDataUrl(contact.logoUrl);
        if (fetched) this.logoDataUrl.set(fetched);
      } catch {}
    }
  }

  async printOrderComanda(order?: OrderSummary | null): Promise<void> {
    const target = order ?? this.selectedOrder();
    if (!target) return;
    await this.ensureLogoLoaded();
    printComanda(this.toThermalData(target));
  }

  async printOrderTicket(order?: OrderSummary | null): Promise<void> {
    const target = order ?? this.selectedOrder();
    if (!target) return;
    await this.ensureLogoLoaded();
    printTicket(this.toThermalData(target));
  }

  backToList(): void { this.selectedOrderId.set(null); }
  fulfillmentLabel(type: string): string {
    return ({ Delivery: 'Entrega a domicilio', Pickup: 'Recolección', DineIn: 'Consumo en el negocio' } as Record<string, string>)[type] ?? type;
  }
  actionForOrder(order: OrderSummary): OrderAction[] {
    if (order.status === 'PendingConfirmation' && order.paymentStatus === 'Paid') {
      return ['accept', 'cancel'];
    }
    return this.actionFor(order.status);
  }
  actionFor(status: string): OrderAction[] {
    const actions: Record<string, OrderAction[]> = {
      PendingConfirmation: ['accept', 'reject'], Accepted: ['prepare', 'cancel'], Preparing: ['ready', 'cancel'],
      Ready: ['deliver', 'cancel'], Delivered: ['cancel'],
    };
    return actions[status] ?? [];
  }
  actionLabel(action: string): string {
    return ({ accept: 'Aceptar pedido', reject: 'Rechazar', prepare: 'Comenzar preparación', ready: 'Marcar como listo', deliver: 'Marcar entregado', cancel: 'Cancelar pedido' } as Record<string, string>)[action] ?? action;
  }

  async followNotification(notification: BusinessNotificationSummary): Promise<void> {
    try { await this.api.markOrderNotificationRead(notification.id); } catch { /* Sigue disponible en la bandeja. */ }
    await this.load();
    if (this.orders().some(order => order.id === notification.orderId)) {
      this.openOrder(notification.orderId);
      setTimeout(() => document.getElementById('order-detail')?.scrollIntoView({ behavior: 'smooth', block: 'start' }), 50);
    }
  }

  async changeStatus(order: OrderSummary, action: OrderAction): Promise<void> {
    if (this.busyId()) return;
    if (action === 'cancel') {
      const message = order.deliveredAtUtc
        ? 'El pedido ya fue entregado. Se cancelará sin devolver existencias automáticamente y se notificará al negocio para el ajuste manual.'
        : order.paymentStatus === 'Paid'
          ? 'Este pedido ya fue cobrado en Caja. Al cancelarlo deberás realizar el reembolso o ajuste manual correspondiente (si tenía stock reservado, se liberará automáticamente).'
          : '¿Confirmas que deseas cancelar este pedido? Si tenía stock reservado, se liberará automáticamente.';
      this.cancelConfirmModal.set({ order, message, isPaid: order.paymentStatus === 'Paid' });
      return;
    }
    await this.executeChangeStatus(order, action);
  }

  closeCancelConfirmModal(): void {
    this.cancelConfirmModal.set(null);
  }

  async confirmCancelOrder(): Promise<void> {
    const modal = this.cancelConfirmModal();
    if (!modal) return;
    this.cancelConfirmModal.set(null);
    await this.executeChangeStatus(modal.order, 'cancel');
  }

  closeErrorModal(): void {
    this.errorModal.set(null);
  }

  private async executeChangeStatus(order: OrderSummary, action: OrderAction): Promise<void> {
    this.busyId.set(order.id); this.error.set(''); this.success.set('');
    try {
      await this.api.changeOrderStatus(order.id, action, this.statusNote.trim() || undefined);
      this.statusNote = '';
      this.success.set(action === 'accept' ? 'Pedido aceptado. Ya puedes comenzar a surtirlo.' : `Pedido actualizado: ${this.actionLabel(action).toLowerCase()}.`);
      await this.load(false);
    } catch (err: unknown) {
      const problem = (err as { error?: { detail?: string; title?: string } })?.error;
      const message = problem?.detail || problem?.title || 'No se pudo actualizar el pedido. Puede que su estado haya cambiado o que falten existencias. Actualiza e inténtalo de nuevo.';
      this.errorModal.set({ title: 'No se pudo actualizar el pedido', message });
    } finally { this.busyId.set(''); }
  }

  async saveWhatsApp(): Promise<void> {
    this.error.set(''); this.success.set('');
    try {
      this.contact.set(await this.api.updateBusinessWhatsApp(this.whatsAppNumber.trim()));
      this.whatsAppNumber = this.contact()?.whatsAppNumber ?? '';
      this.success.set('Número de WhatsApp actualizado para los enlaces de pedido.');
    } catch { this.error.set('No se pudo guardar el WhatsApp. Usa el formato internacional con código de país; esta opción requiere permisos de propietario.'); }
  }
}
