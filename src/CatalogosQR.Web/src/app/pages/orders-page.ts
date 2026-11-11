import { Component, OnDestroy, OnInit, signal } from '@angular/core';
import { CurrencyPipe, DatePipe, DecimalPipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { ApiService } from '../core/api.service';
import { BusinessContactSummary, BusinessNotificationSummary, OrderSummary } from '../core/contracts';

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
  readonly loading = signal(true);
  readonly busyId = signal('');
  readonly error = signal('');
  readonly success = signal('');
  whatsAppNumber = '';
  statusNote = '';
  private refreshTimer?: ReturnType<typeof setInterval>;

  constructor(private api: ApiService) {}

  async ngOnInit(): Promise<void> {
    await this.load();
    this.refreshTimer = setInterval(() => void this.load(false), 30000);
  }

  ngOnDestroy(): void { if (this.refreshTimer) clearInterval(this.refreshTimer); }

  async load(showLoading = true): Promise<void> {
    if (showLoading) this.loading.set(true);
    this.error.set('');
    try {
      const results = await Promise.allSettled([this.api.orders(), this.api.orderNotifications(true), this.api.businessContact()]);
      if (results[0].status === 'fulfilled') this.orders.set(results[0].value);
      else this.error.set('No se pudieron cargar los pedidos. Verifica que el módulo esté activo.');
      if (results[1].status === 'fulfilled') this.notifications.set(results[1].value);
      if (results[2].status === 'fulfilled') {
        this.contact.set(results[2].value);
        this.whatsAppNumber = results[2].value.whatsAppNumber ?? '';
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
  openOrder(orderId: string): void { this.selectedOrderId.set(orderId); }
  backToList(): void { this.selectedOrderId.set(null); }
  fulfillmentLabel(type: string): string {
    return ({ Delivery: 'Entrega a domicilio', Pickup: 'Recolección', DineIn: 'Consumo en el negocio' } as Record<string, string>)[type] ?? type;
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
    if (action === 'cancel' && !window.confirm(order.deliveredAtUtc
      ? 'El pedido ya fue entregado. Se cancelará sin devolver existencias automáticamente y se notificará al negocio para el ajuste manual.'
      : '¿Cancelar este pedido? Si tenía stock descontado, se devolverá automáticamente.')) return;
    this.busyId.set(order.id); this.error.set(''); this.success.set('');
    try {
      await this.api.changeOrderStatus(order.id, action, this.statusNote.trim() || undefined);
      this.statusNote = '';
      this.success.set(action === 'accept' ? 'Pedido aceptado. Ya puedes comenzar a surtirlo.' : `Pedido actualizado: ${this.actionLabel(action).toLowerCase()}.`);
      await this.load(false);
    } catch {
      this.error.set('No se pudo actualizar el pedido. Puede que su estado haya cambiado o que falte existencias. Actualiza e inténtalo de nuevo.');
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
