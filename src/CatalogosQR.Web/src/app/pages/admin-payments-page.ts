import { CurrencyPipe, DatePipe } from '@angular/common';
import { Component, OnInit, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ApiService } from '../core/api.service';
import { PaymentReviewItem, ProblemDetails } from '../core/contracts';

@Component({
  selector: 'app-admin-payments-page', standalone: true, imports: [CurrencyPipe, DatePipe, FormsModule],
  templateUrl: './admin-payments-page.html', styleUrl: './admin-payments-page.css',
})
export class AdminPaymentsPage implements OnInit {
  readonly items = signal<PaymentReviewItem[]>([]); readonly loading = signal(true); readonly error = signal(''); readonly busyId = signal('');
  readonly notes: Record<string, string> = {};
  constructor(private api: ApiService) {}
  async ngOnInit(): Promise<void> { await this.load(); }
  async review(item: PaymentReviewItem, approve: boolean): Promise<void> {
    if (approve && !globalThis.confirm(`¿Aprobar la transferencia de ${item.businessName}? La aprobación activa o renueva Premium.`)) return;
    this.busyId.set(item.paymentId); this.error.set('');
    try { await this.api.reviewPayment(item.paymentId, approve, this.notes[item.paymentId]); await this.load(); }
    catch (error: unknown) { const body = (error as { error?: ProblemDetails }).error; this.error.set(body?.detail || body?.title || 'No se pudo revisar este pago. Comprueba que tu cuenta tenga permisos de superadministrador.'); }
    finally { this.busyId.set(''); }
  }
  private async load(): Promise<void> { this.loading.set(true); try { this.items.set(await this.api.pendingPayments()); } catch (error: unknown) { const status = (error as { status?: number }).status; this.error.set(status === 401 || status === 403 ? 'Acceso restringido. Inicia sesión con una cuenta de superadministrador.' : 'No se pudieron consultar las transferencias pendientes.'); } finally { this.loading.set(false); } }
}
