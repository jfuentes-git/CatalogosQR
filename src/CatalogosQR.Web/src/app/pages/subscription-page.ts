import { CurrencyPipe, DatePipe, DecimalPipe } from '@angular/common';
import { Component, OnInit, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ApiService } from '../core/api.service';
import { CheckoutPaymentResult, ExchangeRateSummary, PaymentReceipt, ProblemDetails, PublicPlanSummary, SubscriptionHistoryItem, SubscriptionSummary } from '../core/contracts';

@Component({
  selector: 'app-subscription-page', standalone: true, imports: [FormsModule, DatePipe, CurrencyPipe, DecimalPipe],
  templateUrl: './subscription-page.html', styleUrl: './subscription-page.css',
})
export class SubscriptionPage implements OnInit {
  readonly subscription = signal<SubscriptionSummary | null>(null);
  readonly history = signal<SubscriptionHistoryItem[]>([]);
  readonly receipt = signal<PaymentReceipt | null>(null);
  readonly checkout = signal<CheckoutPaymentResult | null>(null);
  readonly plans = signal<PublicPlanSummary[]>([]);
  readonly exchangeRate = signal<ExchangeRateSummary | null>(null);
  readonly selectedPlanCode = signal('');
  readonly selectedModules = signal<string[]>([]);
  readonly loading = signal(true); readonly busy = signal(false); readonly error = signal(''); readonly success = signal('');
  reference = ''; transferDate = ''; payerEmail = '';
  paymentMethod: 'transfer' | 'card' | 'oxxo' = 'transfer';

  constructor(private api: ApiService) {}

  async ngOnInit(): Promise<void> {
    try {
      const [current, history, plans] = await Promise.all([this.api.currentSubscription(), this.api.subscriptionHistory(), this.api.publicPlans()]);
      this.subscription.set(current); this.history.set(history); this.plans.set(plans.filter(x => x.code !== 'FREE'));
      const target = plans.find(x => x.code === current.effectivePlanCode) ?? plans.find(x => x.code === 'STANDARD') ?? plans[0];
      if (target) this.choosePlan(target);
      try { this.exchangeRate.set(await this.api.exchangeRateUsdMxn()); }
      catch { this.error.set('No hay un tipo de cambio disponible para cotizar. Intenta más tarde; no se afectará tu inicio de sesión.'); }
    } catch { this.error.set('No pudimos consultar tu suscripción y planes. Inicia sesión con la cuenta del negocio e inténtalo otra vez.'); }
    finally { this.loading.set(false); }
  }

  choosePlan(plan: PublicPlanSummary): void { this.selectedPlanCode.set(plan.code); this.selectedModules.set([...plan.availableModules]); }
  toggleModule(code: string, checked: boolean): void { this.selectedModules.update(x => checked ? [...new Set([...x, code])] : x.filter(item => item !== code)); }
  selectedPlan(): PublicPlanSummary | undefined { return this.plans().find(x => x.code === this.selectedPlanCode()); }
  amountMxn(): number { const plan = this.selectedPlan(); const rate = this.exchangeRate()?.rate; return plan && rate ? Math.round(plan.price * rate * 100) / 100 : 0; }
  limit(value: number): string { return value < 0 ? 'Ilimitado' : String(value); }
  moduleName(code: string): string { return code === 'ORDERS' ? 'Pedidos' : code === 'INVENTORY' ? 'Inventario' : code; }

  freePlanLimitText(): string {
    const limit = this.subscription()?.productLimit;
    if (limit === undefined || limit === null) return 'consulta el límite vigente del plan';
    if (limit < 0) return 'productos sin límite';
    return limit === 1 ? '1 producto' : `hasta ${limit} productos`;
  }

  async submitTransfer(): Promise<void> {
    if (!this.amountMxn() || !this.reference.trim() || !this.selectedPlanCode()) return;
    this.error.set(''); this.success.set(''); this.busy.set(true);
    try {
      const receipt = await this.api.submitTransfer(this.selectedPlanCode(), this.selectedModules(), this.amountMxn(), this.reference.trim(), this.transferDate || undefined);
      this.receipt.set(receipt);
      this.success.set(`Referencia registrada para ${this.selectedPlan()?.name ?? this.selectedPlanCode()}. El plan y los módulos se activarán al aprobarse el pago.`);
      this.reference = ''; this.transferDate = '';
      const [current, history] = await Promise.all([this.api.currentSubscription(), this.api.subscriptionHistory()]);
      this.subscription.set(current); this.history.set(history);
    } catch (error: unknown) {
      const body = (error as { error?: ProblemDetails }).error;
      this.error.set(body?.detail || body?.title || 'No se pudo registrar la referencia.');
    } finally { this.busy.set(false); }
  }

  async startAutomatedPayment(method: 1 | 2): Promise<void> {
    const plan = this.selectedPlan();
    if (!plan || !this.amountMxn() || !this.payerEmail.trim()) return;
    this.error.set(''); this.success.set(''); this.busy.set(true);
    try {
      const checkout = await this.api.createMercadoPagoCheckout(this.amountMxn(), `Suscripción ${plan.name}`, method, this.payerEmail.trim());
      this.checkout.set(checkout);
      if (checkout.checkoutUrl) window.location.assign(checkout.checkoutUrl);
      else this.error.set('Mercado Pago no devolvió una URL de checkout.');
    } catch (error: unknown) {
      const body = (error as { error?: ProblemDetails }).error;
      this.error.set(body?.detail || body?.title || 'No se pudo iniciar el checkout.');
    } finally { this.busy.set(false); }
  }

  statusLabel(status?: string | null): string {
    return ({ Active: 'Activa', PendingActivation: 'Pendiente de validación', Suspended: 'Suspendida', Canceled: 'Cancelada', Expired: 'Vencida' } as Record<string, string>)[status ?? ''] ?? status ?? '—';
  }
}
