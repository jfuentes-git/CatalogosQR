import { CurrencyPipe, DatePipe, DecimalPipe } from '@angular/common';
import { Component, OnInit, computed, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { ApiService } from '../core/api.service';
import { TenantPaymentItem } from '../core/contracts';

@Component({
  selector: 'app-payments-history-page',
  standalone: true,
  imports: [CurrencyPipe, DatePipe, DecimalPipe, RouterLink],
  templateUrl: './payments-history-page.html',
  styleUrl: './payments-history-page.css',
})
export class PaymentsHistoryPage implements OnInit {
  readonly items = signal<TenantPaymentItem[]>([]);
  readonly loading = signal(true);
  readonly error = signal('');

  readonly approvedCount = computed(() =>
    this.items().filter(x => x.status === 'Approved' || x.status === 'Verified').length
  );
  readonly pendingCount = computed(() =>
    this.items().filter(x => x.status === 'Submitted' || x.status === 'UnderReview' || x.status === 'Pending').length
  );

  constructor(private api: ApiService) {}

  async ngOnInit(): Promise<void> {
    await this.load();
  }

  statusLabel(status: string): string {
    switch (status) {
      case 'Submitted':
      case 'UnderReview':
        return 'En revisión';
      case 'Pending':
        return 'Pendiente';
      case 'Approved':
      case 'Verified':
        return 'Aprobado';
      case 'Rejected':
        return 'Rechazado';
      case 'Cancelled':
        return 'Cancelado';
      case 'Refunded':
        return 'Reembolsado';
      default:
        return status;
    }
  }

  statusClass(status: string): string {
    switch (status) {
      case 'Approved':
      case 'Verified':
        return 'status-approved';
      case 'Submitted':
      case 'UnderReview':
      case 'Pending':
        return 'status-pending';
      case 'Rejected':
      case 'Cancelled':
      case 'Refunded':
        return 'status-rejected';
      default:
        return '';
    }
  }

  methodLabel(item: TenantPaymentItem): string {
    if (item.provider === 'MercadoPago') {
      return item.method === 'MercadoPagoOxxo' ? 'Mercado Pago (OXXO)' : 'Mercado Pago (Tarjeta)';
    }
    return 'Transferencia bancaria';
  }

  methodIcon(item: TenantPaymentItem): string {
    if (item.provider === 'MercadoPago') {
      return item.method === 'MercadoPagoOxxo' ? '🏪' : '💳';
    }
    return '⇄';
  }

  private async load(): Promise<void> {
    this.loading.set(true);
    this.error.set('');
    try {
      this.items.set(await this.api.tenantPayments());
    } catch {
      this.error.set('No se pudo cargar el historial de pagos. Por favor, inténtalo más tarde.');
    } finally {
      this.loading.set(false);
    }
  }
}
