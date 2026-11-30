import { CurrencyPipe, DatePipe, DecimalPipe } from '@angular/common';
import { Component, HostListener, OnInit, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router, ActivatedRoute, RouterLink } from '@angular/router';
import { ApiService } from '../core/api.service';
import { CheckoutPaymentResult, ExchangeRateSummary, PaymentReceipt, ProblemDetails, PublicPlanSummary, SubscriptionHistoryItem, SubscriptionSummary } from '../core/contracts';

@Component({
  selector: 'app-subscription-page', standalone: true, imports: [FormsModule, DatePipe, CurrencyPipe, DecimalPipe, RouterLink],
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
  readonly allModuleCodes = ['INVENTORY', 'ORDERS', 'CASHIER', 'DASHBOARD', 'CUSTOMERS'];
  readonly loading = signal(true); readonly busy = signal(false); readonly savingModules = signal(false);
  readonly error = signal(''); readonly success = signal(''); readonly modulesMessage = signal('');
  readonly alertModal = signal<{ title: string; message: string } | null>(null);
  reference = ''; transferDate = ''; payerEmail = '';
  paymentMethod: 'transfer' | 'card' | 'oxxo' = 'transfer';

  constructor(private api: ApiService, private route: ActivatedRoute, private router: Router) {}

  async ngOnInit(): Promise<void> {
    const storedEmail = sessionStorage.getItem('catalogosqr.user-email') || localStorage.getItem('catalogosqr.user-email');
    if (storedEmail) {
      this.payerEmail = storedEmail;
    }

    const query = this.route.snapshot.queryParamMap;
    const statusParam = (query.get('status') || query.get('collection_status'))?.toLowerCase();
    if (statusParam === 'success' || statusParam === 'approved') {
      this.success.set('¡Pago realizado con éxito! Tu suscripción y módulos se están actualizando.');
    } else if (statusParam === 'pending' || statusParam === 'in_process') {
      this.success.set('Tu pago con Mercado Pago está pendiente de confirmación. En cuanto se acredite, tu suscripción se activará automáticamente.');
    } else if (statusParam === 'failure' || statusParam === 'rejected') {
      this.error.set('El pago en Mercado Pago no se completó o fue cancelado. Puedes intentar nuevamente con otro método de pago.');
    }

    try {
      const [current, history, plans] = await Promise.all([
        this.api.currentSubscription(),
        this.api.subscriptionHistory(),
        this.api.publicPlans(),
        this.api.refreshCurrentModules().catch(() => [])
      ]);
      this.subscription.set(current); this.history.set(history); this.plans.set(plans.filter(x => x.code !== 'FREE'));
      const target = plans.find(x => x.code === current.effectivePlanCode) ?? plans.find(x => x.code === 'STANDARD') ?? plans[0];
      if (target) this.choosePlan(target);
      try { this.exchangeRate.set(await this.api.exchangeRateUsdMxn()); }
      catch { this.error.set('No hay un tipo de cambio disponible para cotizar. Intenta más tarde; no se afectará tu inicio de sesión.'); }

      if (statusParam === 'success' || statusParam === 'approved') {
        setTimeout(async () => {
          try {
            const [refreshedCurrent, refreshedHistory] = await Promise.all([this.api.currentSubscription(), this.api.subscriptionHistory()]);
            this.subscription.set(refreshedCurrent);
            this.history.set(refreshedHistory);
          } catch {
            // silencio en caso de reintento en segundo plano
          }
        }, 2500);
      }
    } catch { this.error.set('No pudimos consultar tu suscripción y planes. Inicia sesión con la cuenta del negocio e inténtalo otra vez.'); }
    finally { this.loading.set(false); }

    this.api.userInfo().then(info => {
      if (info?.email) {
        if (!this.payerEmail) {
          this.payerEmail = info.email;
        }
        localStorage.setItem('catalogosqr.user-email', info.email);
        sessionStorage.setItem('catalogosqr.user-email', info.email);
      }
    }).catch(() => {});
  }

  choosePlan(plan: PublicPlanSummary): void {
    this.selectedPlanCode.set(plan.code);
    this.modulesMessage.set('');
    const sub = this.subscription();
    if (sub?.hasPremiumAccess && sub.effectivePlanCode === plan.code && this.api.modulesLoaded()) {
      const enabled = this.api.activeModules()
        .filter(m => m.isAvailable && plan.availableModules.includes(m.moduleCode))
        .map(m => m.moduleCode);
      this.selectedModules.set(enabled);
    } else {
      this.selectedModules.set([...plan.availableModules]);
    }
  }
  toggleModule(code: string, checked: boolean): void {
    this.modulesMessage.set('');
    this.selectedModules.update(x => checked ? [...new Set([...x, code])] : x.filter(item => item !== code));
  }
  async saveActivePlanModules(): Promise<void> {
    if (!this.isCurrentPlanActive()) return;
    this.savingModules.set(true); this.modulesMessage.set(''); this.error.set('');
    try {
      await this.api.saveCurrentModules(this.selectedModules());
      this.modulesMessage.set('Configuración de módulos guardada. El menú lateral se actualizó.');
    } catch (error: unknown) {
      const body = (error as { error?: ProblemDetails }).error;
      const message = body?.detail || body?.title || 'No se pudo guardar la configuración de módulos.';
      this.error.set(message);
      this.alertModal.set({ title: 'Aviso de módulos', message });
    } finally { this.savingModules.set(false); }
  }
  selectedPlan(): PublicPlanSummary | undefined { return this.plans().find(x => x.code === this.selectedPlanCode()); }
  amountMxn(): number { const plan = this.selectedPlan(); const rate = this.exchangeRate()?.rate; return plan && rate ? Math.round(plan.price * rate * 100) / 100 : 0; }
  limit(value: number): string { return value < 0 ? 'Ilimitado' : String(value); }
  moduleName(code: string): string { return code === 'ORDERS' ? 'Pedidos' : code === 'INVENTORY' ? 'Inventario' : code === 'CASHIER' ? 'Caja' : code === 'DASHBOARD' ? 'Dashboard BI' : code === 'CUSTOMERS' ? 'Clientes' : code; }

  freePlanLimitText(): string {
    const limit = this.subscription()?.productLimit;
    if (limit === undefined || limit === null) return 'consulta el límite vigente del plan';
    if (limit < 0) return 'productos sin límite';
    return limit === 1 ? '1 producto' : `hasta ${limit} productos`;
  }

  isCurrentPlanActive(): boolean {
    const sub = this.subscription();
    return !!(sub?.hasPremiumAccess && sub.effectivePlanCode === this.selectedPlanCode());
  }

  currentActivePlan(): PublicPlanSummary | undefined {
    const code = this.subscription()?.effectivePlanCode;
    return this.plans().find(p => p.code === code);
  }

  changeTierType(): 'current' | 'upgrade' | 'downgrade' | 'none' {
    const sub = this.subscription();
    if (!sub?.hasPremiumAccess) return 'none';
    if (sub.effectivePlanCode === this.selectedPlanCode()) return 'current';
    const currentPrice = this.currentActivePlan()?.price ?? 0;
    const targetPrice = this.selectedPlan()?.price ?? 0;
    if (targetPrice > currentPrice) return 'upgrade';
    if (targetPrice < currentPrice) return 'downgrade';
    return 'none';
  }

  closeAlertModal(): void {
    this.alertModal.set(null);
  }

  @HostListener('window:keydown.escape')
  onEscape(): void {
    if (this.alertModal()) {
      this.closeAlertModal();
    }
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
      const message = body?.detail || body?.title || 'No se pudo registrar la referencia.';
      this.error.set(message);
      this.alertModal.set({
        title: 'Aviso de suscripción',
        message
      });
    } finally { this.busy.set(false); }
  }

  async startAutomatedPayment(method: 1 | 2): Promise<void> {
    const plan = this.selectedPlan();
    if (!plan || !this.amountMxn() || !this.payerEmail.trim()) return;
    this.error.set(''); this.success.set(''); this.busy.set(true);
    try {
      const checkout = await this.api.createMercadoPagoCheckout({
        planCode: plan.code,
        modules: this.selectedModules(),
        amount: this.amountMxn(),
        method,
        payerEmail: this.payerEmail.trim(),
        concept: `Suscripción ${plan.name}`
      });
      this.checkout.set(checkout);
      if (checkout.checkoutUrl) window.location.assign(checkout.checkoutUrl);
      else {
        const message = 'Mercado Pago no devolvió una URL de checkout.';
        this.error.set(message);
        this.alertModal.set({ title: 'Aviso de suscripción', message });
      }
    } catch (error: unknown) {
      const body = (error as { error?: ProblemDetails }).error;
      const message = body?.detail || body?.title || 'No se pudo iniciar el checkout.';
      this.error.set(message);
      this.alertModal.set({
        title: 'Aviso de suscripción',
        message
      });
    } finally { this.busy.set(false); }
  }

  statusLabel(status?: string | null): string {
    return ({ Active: 'Activa', PendingActivation: 'Pendiente de validación', Suspended: 'Suspendida', Canceled: 'Cancelada', Expired: 'Vencida' } as Record<string, string>)[status ?? ''] ?? status ?? '—';
  }
}
