import { DatePipe } from '@angular/common';
import { Component, OnInit, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ApiService } from '../core/api.service';
import { PaymentReceipt, ProblemDetails, SubscriptionHistoryItem, SubscriptionSummary } from '../core/contracts';

@Component({
  selector: 'app-subscription-page', standalone: true, imports: [FormsModule, DatePipe],
  templateUrl: './subscription-page.html', styleUrl: './subscription-page.css',
})
export class SubscriptionPage implements OnInit {
  readonly subscription = signal<SubscriptionSummary | null>(null); readonly history = signal<SubscriptionHistoryItem[]>([]); readonly receipt = signal<PaymentReceipt | null>(null);
  readonly loading = signal(true); readonly busy = signal(false); readonly error = signal(''); readonly success = signal('');
  amount: number | null = null; reference = ''; transferDate = '';
  freePlanLimitText(): string {
    const limit = this.subscription()?.productLimit;
    if (limit === undefined || limit === null) return 'consulta el límite vigente del plan';
    if (limit < 0) return 'productos sin límite';
    if (limit === 1) return '1 producto';
    return `hasta ${limit} productos`;
  }
  productLimitText(): string {
    const limit = this.subscription()?.productLimit;
    if (limit === undefined || limit === null) return 'El límite se consultará cuando el servicio esté disponible.';
    if (limit < 0) return 'Sin límite de productos.';
    if (limit === 1) return 'Hasta 1 producto.';
    return `Hasta ${limit} productos.`;
  }
  constructor(private api: ApiService) {}
  async ngOnInit(): Promise<void> { try { const [current, history] = await Promise.all([this.api.currentSubscription(), this.api.subscriptionHistory()]); this.subscription.set(current); this.history.set(history); } catch { this.error.set('No pudimos consultar la suscripción. Inicia sesión con la cuenta del negocio e inténtalo otra vez.'); } finally { this.loading.set(false); } }
  async submitTransfer(): Promise<void> {
    if (!this.amount || !this.reference.trim()) return;
    this.error.set(''); this.success.set(''); this.busy.set(true);
    try { const receipt = await this.api.submitTransfer(this.amount, this.reference.trim(), this.transferDate || undefined); this.receipt.set(receipt); this.success.set('Referencia registrada. Premium permanecerá pendiente hasta que administración valide la transferencia.'); this.amount = null; this.reference = ''; this.transferDate = ''; const [current, history] = await Promise.all([this.api.currentSubscription(), this.api.subscriptionHistory()]); this.subscription.set(current); this.history.set(history); }
    catch (error: unknown) { const body = (error as { error?: ProblemDetails }).error; this.error.set(body?.detail || body?.title || 'No se pudo registrar la referencia.'); }
    finally { this.busy.set(false); }
  }
  statusLabel(status?: string | null): string { return ({ Active: 'Activa', PendingActivation: 'Pendiente de validación', Suspended: 'Suspendida', Canceled: 'Cancelada', Expired: 'Vencida' } as Record<string, string>)[status ?? ''] ?? status ?? '—'; }
}
