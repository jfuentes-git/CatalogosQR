import { CurrencyPipe, DatePipe, DecimalPipe } from '@angular/common';
import { Component, OnInit, computed, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { environment } from '../../environments/environment';
import { ApiService } from '../core/api.service';
import {
  BusinessContactSummary,
  CashPaymentMethod,
  CashRegisterCutSummary,
  CashRegisterSummary,
  CashRegistersOverview,
  CashierOrderSummary,
  DailyCashCutSummary,
  ProblemDetails
} from '../core/contracts';
import { CashCutPrintData, ThermalPrintData, printCashCut, printTicket } from '../core/thermal-printer';

@Component({
  selector: 'app-cashier-page',
  standalone: true,
  imports: [CurrencyPipe, DatePipe, DecimalPipe, FormsModule, RouterLink],
  templateUrl: './cashier-page.html',
  styleUrl: './cashier-page.css',
})
export class CashierPage implements OnInit {
  readonly orders = signal<CashierOrderSummary[]>([]);
  readonly dailyCut = signal<DailyCashCutSummary | null>(null);
  readonly contact = signal<BusinessContactSummary | null>(null);
  readonly logoDataUrl = signal<string | null>(null);
  readonly selectedOrderId = signal<string | null>(null);
  readonly activeTab = signal<'unpaid' | 'paid'>('unpaid');
  readonly loading = signal(true);
  readonly busyPay = signal(false);
  readonly busyCut = signal(false);
  readonly error = signal('');
  readonly success = signal('');

  readonly showCloseCutModal = signal(false);
  readonly closedCutResult = signal<CashRegisterCutSummary | null>(null);
  readonly showMovementModal = signal(false);
  readonly showOpenSessionModal = signal(false);
  readonly showHandoverModal = signal(false);
  readonly showRegistersModal = signal(false);

  readonly registersOverview = signal<CashRegistersOverview | null>(null);
  readonly activeRegisters = computed(() =>
    (this.registersOverview()?.registers ?? []).filter(r => r.isActive)
  );
  selectedRegisterCode = 'CAJA-1';
  newRegisterName = '';
  editingRegisterId = signal<string | null>(null);
  editingRegisterName = '';

  searchTerm = '';
  cutDate = this.todayLocalIso();
  initialFloat = 0;

  closeCutInitialFloat = 0;
  closeCutCountedCash: number | null = null;
  closeCutNote = '';

  movementType: 1 | 2 = 1;
  movementAmount: number | null = null;
  movementReason = '';
  movementNote = '';
  readonly movementBusy = signal(false);
  readonly cashInReasons = ['Cambio / Morraya', 'Aporte de propietario', 'Otro'];
  readonly cashOutReasons = ['Pago a proveedor', 'Gasto operativo', 'Retiro a caja fuerte / banco', 'Propinas', 'Otro'];

  openSessionInitialFloat = 0;
  openSessionNote = '';

  handoverCountedCash: number | null = null;
  handoverNote = '';

  selectedMethod: CashPaymentMethod = 0;
  amountReceived = 0;
  paymentReference = '';
  paymentNote = '';

  readonly selectedOrder = computed(() => {
    const id = this.selectedOrderId();
    return id ? this.orders().find(o => o.id === id) ?? null : null;
  });

  constructor(readonly api: ApiService, private readonly route: ActivatedRoute) {}

  async ngOnInit(): Promise<void> {
    const requestedTab = this.route.snapshot.queryParamMap.get('tab');
    if (requestedTab === 'paid' || requestedTab === 'unpaid') {
      this.activeTab.set(requestedTab);
    }
    const requestedOrderId = this.route.snapshot.queryParamMap.get('orderId');
    if (requestedOrderId) {
      this.selectedOrderId.set(requestedOrderId);
    }
    await this.load();
  }

  private todayLocalIso(): string {
    const d = new Date();
    const y = d.getFullYear();
    const m = String(d.getMonth() + 1).padStart(2, '0');
    const day = String(d.getDate()).padStart(2, '0');
    return `${y}-${m}-${day}`;
  }

  async load(): Promise<void> {
    this.loading.set(true);
    this.error.set('');
    try {
      await this.api.refreshCurrentModules();
      if (!this.api.hasModule('CASHIER')) {
        this.orders.set([]);
        this.dailyCut.set(null);
        return;
      }

      const paymentStatus = this.activeTab() === 'unpaid' ? 0 : 1;
      const [orders, registersOv, contact] = await Promise.all([
        this.api.cashierOrders(paymentStatus, this.searchTerm),
        this.api.cashierRegisters(),
        this.api.businessContact().catch(() => null),
      ]);

      this.registersOverview.set(registersOv);
      const activeList = registersOv.registers.filter(r => r.isActive);
      if (activeList.length > 0 && !activeList.some(r => r.code === this.selectedRegisterCode)) {
        this.selectedRegisterCode = activeList[0].code;
      }

      const cut = await this.api.cashierDailyCut(this.cutDate, this.selectedRegisterCode);

      this.orders.set(orders);
      this.dailyCut.set(cut);
      if (cut.activeOpenSession) {
        this.initialFloat = cut.activeOpenSession.initialFloat;
      }
      if (contact) {
        this.contact.set(contact);
        if (!this.logoDataUrl() && contact.logoUrl) {
          this.api.fetchLogoDataUrl(contact.logoUrl).then(url => {
            if (url) this.logoDataUrl.set(url);
          }).catch(() => {});
        }
      }

      const currentSelected = this.selectedOrderId();
      if (currentSelected && orders.some(o => o.id === currentSelected)) {
        const match = orders.find(o => o.id === currentSelected)!;
        this.preparePaymentForm(match);
      } else if (currentSelected && !this.searchTerm.trim()) {
        const otherTab: 'unpaid' | 'paid' = this.activeTab() === 'unpaid' ? 'paid' : 'unpaid';
        const otherPaymentStatus = otherTab === 'unpaid' ? 0 : 1;
        const otherOrders = await this.api.cashierOrders(otherPaymentStatus, '');
        const matchInOther = otherOrders.find(o => o.id === currentSelected);
        if (matchInOther) {
          this.activeTab.set(otherTab);
          this.orders.set(otherOrders);
          this.preparePaymentForm(matchInOther);
        } else if (orders.length > 0) {
          this.selectOrder(orders[0]);
        } else {
          this.selectedOrderId.set(null);
        }
      } else if (orders.length > 0) {
        this.selectOrder(orders[0]);
      } else {
        this.selectedOrderId.set(null);
      }
    } catch (err: unknown) {
      const body = (err as { error?: ProblemDetails })?.error;
      this.error.set(body?.detail || body?.title || 'No se pudo cargar la información de Caja.');
    } finally {
      this.loading.set(false);
    }
  }

  async switchTab(tab: 'unpaid' | 'paid'): Promise<void> {
    if (this.activeTab() === tab) return;
    this.activeTab.set(tab);
    this.selectedOrderId.set(null);
    this.success.set('');
    await this.load();
  }

  async refreshCutOnly(): Promise<void> {
    if (!this.api.hasModule('CASHIER')) return;
    try {
      const cut = await this.api.cashierDailyCut(this.cutDate, this.selectedRegisterCode);
      this.dailyCut.set(cut);
      if (cut.activeOpenSession) {
        this.initialFloat = cut.activeOpenSession.initialFloat;
      }
    } catch {
      this.error.set('No se pudo consultar el corte del día seleccionado.');
    }
  }

  selectOrder(order: CashierOrderSummary): void {
    this.selectedOrderId.set(order.id);
    this.success.set('');
    this.error.set('');
    this.preparePaymentForm(order);
  }

  private preparePaymentForm(order: CashierOrderSummary): void {
    this.selectedMethod = 0;
    this.amountReceived = Number(order.subtotal.toFixed(2));
    this.paymentReference = '';
    this.paymentNote = '';
  }

  setMethod(method: CashPaymentMethod, order: CashierOrderSummary): void {
    this.selectedMethod = method;
    if (method === 0) {
      this.amountReceived = Number(order.subtotal.toFixed(2));
    }
  }

  setExactCash(order: CashierOrderSummary): void {
    this.amountReceived = Number(order.subtotal.toFixed(2));
  }

  setQuickCash(amount: number): void {
    this.amountReceived = amount;
  }

  changeAmount(order: CashierOrderSummary): number {
    if (this.selectedMethod !== 0) return 0;
    const diff = (Number(this.amountReceived) || 0) - order.subtotal;
    return diff > 0 ? Math.round(diff * 100) / 100 : 0;
  }

  isOrderPayable(order: CashierOrderSummary): boolean {
    return order.status !== 'Rejected' && order.status !== 'Canceled';
  }

  isBlockedByOtherCashier(): boolean {
    const open = this.dailyCut()?.activeOpenSession;
    return !!(open && !open.isOwnedByCurrentUser);
  }

  canSubmitPayment(order: CashierOrderSummary): boolean {
    if (
      order.paymentStatus === 'Paid' ||
      !this.isOrderPayable(order) ||
      this.busyPay() ||
      this.dailyCut()?.isRegisterClosed ||
      !this.dailyCut()?.activeOpenSession ||
      this.isBlockedByOtherCashier()
    ) return false;
    if (this.selectedMethod === 0) {
      return (Number(this.amountReceived) || 0) >= order.subtotal;
    }
    return true;
  }

  subtotalWithoutTax(total: number): number {
    return Math.round((total / 1.16) * 100) / 100;
  }

  tax16Amount(total: number): number {
    return Math.round((total - this.subtotalWithoutTax(total)) * 100) / 100;
  }

  expectedDrawerCash(): number {
    const cut = this.dailyCut();
    const sessionCash = cut?.currentSessionNetCash ?? cut?.netCashInDrawer ?? 0;
    const cashIn = cut?.currentSessionCashInTotal ?? 0;
    const cashOut = cut?.currentSessionCashOutTotal ?? 0;
    return Math.round(((Number(this.initialFloat) || 0) + sessionCash + cashIn - cashOut) * 100) / 100;
  }

  closeCutExpectedCash(): number {
    const cut = this.dailyCut();
    const sessionCash = cut?.currentSessionNetCash ?? 0;
    const cashIn = cut?.currentSessionCashInTotal ?? 0;
    const cashOut = cut?.currentSessionCashOutTotal ?? 0;
    return Math.round(((Number(this.closeCutInitialFloat) || 0) + sessionCash + cashIn - cashOut) * 100) / 100;
  }

  closeCutDifference(): number {
    return Math.round(((Number(this.closeCutCountedCash) || 0) - this.closeCutExpectedCash()) * 100) / 100;
  }

  openCloseCutModal(): void {
    this.error.set('');
    this.closeCutInitialFloat = Number(this.dailyCut()?.activeOpenSession?.initialFloat ?? this.initialFloat ?? 0);
    this.closeCutCountedCash = null;
    this.closeCutNote = '';
    this.showCloseCutModal.set(true);
  }

  openMovementModal(type: 1 | 2): void {
    this.error.set('');
    this.movementType = type;
    this.movementAmount = null;
    this.movementReason = type === 1 ? this.cashInReasons[0] : this.cashOutReasons[0];
    this.movementNote = '';
    this.showMovementModal.set(true);
  }

  async confirmCashMovement(): Promise<void> {
    const session = this.dailyCut()?.activeOpenSession;
    if (!session || this.movementBusy()) return;
    const amount = Number(this.movementAmount ?? 0);
    if (amount <= 0) {
      this.error.set('El monto del movimiento debe ser mayor a cero.');
      return;
    }
    if (!this.movementReason.trim()) {
      this.error.set('Selecciona el motivo del movimiento.');
      return;
    }
    if (this.movementReason === 'Otro' && !this.movementNote.trim()) {
      this.error.set('Cuando el motivo es "Otro", captura una nota descriptiva.');
      return;
    }
    this.movementBusy.set(true);
    this.error.set('');
    this.success.set('');
    try {
      await this.api.registerCashierMovement(session.id, {
        movementType: this.movementType,
        amount,
        reason: this.movementReason.trim(),
        note: this.movementNote.trim() || undefined,
      });
      this.showMovementModal.set(false);
      this.success.set(this.movementType === 1 ? 'Entrada de efectivo registrada.' : 'Retiro de efectivo registrado.');
      await this.refreshCutOnly();
    } catch (err: unknown) {
      const body = (err as { error?: ProblemDetails })?.error;
      this.error.set(body?.detail || body?.title || 'No se pudo registrar el movimiento de efectivo.');
    } finally {
      this.movementBusy.set(false);
    }
  }

  openNewSessionModal(): void {
    this.error.set('');
    this.openSessionInitialFloat = Number(this.initialFloat || 0);
    this.openSessionNote = '';
    this.showOpenSessionModal.set(true);
  }

  openHandoverModal(): void {
    this.error.set('');
    this.handoverCountedCash = null;
    this.handoverNote = '';
    this.showHandoverModal.set(true);
  }

  handoverDifference(): number {
    if (this.handoverCountedCash === null || this.handoverCountedCash === undefined) return 0;
    return Math.round(((Number(this.handoverCountedCash) || 0) - this.expectedDrawerCash()) * 100) / 100;
  }

  openRegistersModal(): void {
    this.error.set('');
    this.newRegisterName = '';
    this.editingRegisterId.set(null);
    this.showRegistersModal.set(true);
  }

  selectedRegisterName(): string {
    const found = this.registersOverview()?.registers.find(r => r.code === this.selectedRegisterCode);
    return found ? `${found.name} (${found.code})` : this.selectedRegisterCode;
  }

  async createRegister(): Promise<void> {
    const name = this.newRegisterName.trim();
    if (!name || this.busyCut()) return;
    this.busyCut.set(true);
    this.error.set('');
    this.success.set('');
    try {
      const created = await this.api.createCashierRegister(name);
      this.newRegisterName = '';
      this.registersOverview.set(await this.api.cashierRegisters());
      this.success.set(`Caja «${created.name}» (${created.code}) creada correctamente.`);
    } catch (err: unknown) {
      const body = (err as { error?: ProblemDetails })?.error;
      this.error.set(body?.detail || body?.title || 'No se pudo crear la caja.');
    } finally {
      this.busyCut.set(false);
    }
  }

  startRenameRegister(reg: CashRegisterSummary): void {
    this.editingRegisterId.set(reg.id);
    this.editingRegisterName = reg.name;
  }

  async saveRegisterName(reg: CashRegisterSummary): Promise<void> {
    const name = this.editingRegisterName.trim();
    if (!name || this.busyCut()) return;
    this.busyCut.set(true);
    this.error.set('');
    try {
      await this.api.updateCashierRegister(reg.id, { name, isActive: reg.isActive });
      this.editingRegisterId.set(null);
      this.registersOverview.set(await this.api.cashierRegisters());
      this.success.set(`Nombre de caja actualizado a «${name}».`);
    } catch (err: unknown) {
      const body = (err as { error?: ProblemDetails })?.error;
      this.error.set(body?.detail || body?.title || 'No se pudo actualizar la caja.');
    } finally {
      this.busyCut.set(false);
    }
  }

  async toggleRegisterActive(reg: CashRegisterSummary): Promise<void> {
    if (this.busyCut()) return;
    this.busyCut.set(true);
    this.error.set('');
    try {
      await this.api.updateCashierRegister(reg.id, { name: reg.name, isActive: !reg.isActive });
      const ov = await this.api.cashierRegisters();
      this.registersOverview.set(ov);
      const activeList = ov.registers.filter(r => r.isActive);
      if (activeList.length > 0 && !activeList.some(r => r.code === this.selectedRegisterCode)) {
        this.selectedRegisterCode = activeList[0].code;
        await this.refreshCutOnly();
      }
      this.success.set(reg.isActive ? `Caja «${reg.name}» desactivada.` : `Caja «${reg.name}» reactivada.`);
    } catch (err: unknown) {
      const body = (err as { error?: ProblemDetails })?.error;
      this.error.set(body?.detail || body?.title || 'No se pudo cambiar el estado de la caja.');
    } finally {
      this.busyCut.set(false);
    }
  }

  async confirmCloseCut(): Promise<void> {
    if (this.busyCut() || this.closeCutCountedCash === null || this.closeCutCountedCash < 0) return;
    this.busyCut.set(true);
    this.error.set('');
    this.success.set('');
    try {
      const closed = await this.api.closeCashierDailyCut({
        date: this.cutDate,
        registerCode: this.selectedRegisterCode,
        initialFloat: Number(this.closeCutInitialFloat) || 0,
        countedCash: Number(this.closeCutCountedCash) || 0,
        note: this.closeCutNote.trim() || undefined,
      });
      this.showCloseCutModal.set(false);
      this.closedCutResult.set(closed);
      this.success.set(`Corte ${closed.cutNumber} generado y caja cerrada.`);
      await this.refreshCutOnly();
    } catch (err: unknown) {
      const body = (err as { error?: ProblemDetails })?.error;
      this.error.set(body?.detail || body?.title || 'No se pudo generar el corte de caja.');
    } finally {
      this.busyCut.set(false);
    }
  }

  async confirmOpenNewSession(): Promise<void> {
    if (this.busyCut()) return;
    this.busyCut.set(true);
    this.error.set('');
    this.success.set('');
    try {
      const session = await this.api.openCashierSession({
        registerCode: this.selectedRegisterCode,
        initialFloat: Number(this.openSessionInitialFloat) || 0,
        note: this.openSessionNote.trim() || undefined,
      });
      this.initialFloat = session.initialFloat;
      this.showOpenSessionModal.set(false);
      this.success.set(`Nueva sesión ${session.cutNumber} abierta en ${session.registerCode}. Ya puedes registrar cobros.`);
      await this.refreshCutOnly();
    } catch (err: unknown) {
      const body = (err as { error?: ProblemDetails })?.error;
      this.error.set(body?.detail || body?.title || 'No se pudo abrir la nueva sesión de caja.');
    } finally {
      this.busyCut.set(false);
    }
  }

  async confirmHandoverSession(): Promise<void> {
    const session = this.dailyCut()?.activeOpenSession;
    if (!session || this.busyCut()) return;
    this.busyCut.set(true);
    this.error.set('');
    this.success.set('');
    try {
      const updated = await this.api.handoverCashierSession(session.id, {
        countedCash: this.handoverCountedCash !== null && this.handoverCountedCash !== undefined ? Number(this.handoverCountedCash) : undefined,
        note: this.handoverNote.trim() || undefined,
      });
      this.showHandoverModal.set(false);
      this.success.set(`Responsabilidad de la sesión ${updated.cutNumber} transferida correctamente. Puedes continuar cobrando.`);
      await this.refreshCutOnly();
    } catch (err: unknown) {
      const body = (err as { error?: ProblemDetails })?.error;
      this.error.set(body?.detail || body?.title || 'No se pudo realizar la entrega de responsabilidad.');
    } finally {
      this.busyCut.set(false);
    }
  }

  async printCutReceipt(cut: CashRegisterCutSummary): Promise<void> {
    const contact = this.contact();
    if (!this.logoDataUrl() && contact?.logoUrl) {
      try {
        const fetched = await this.api.fetchLogoDataUrl(contact.logoUrl);
        if (fetched) this.logoDataUrl.set(fetched);
      } catch {}
    }

    const logoUrl = this.logoDataUrl() || (contact?.logoUrl ? (contact.logoUrl.startsWith('http') ? contact.logoUrl : `${environment.apiBaseUrl}${contact.logoUrl.startsWith('/') ? '' : '/'}${contact.logoUrl}`) : null);

    const data: CashCutPrintData = {
      businessName: contact?.businessName || 'CatálogosQR',
      logoUrl,
      primaryColor: contact?.primaryColor || '#0d8a5b',
      registerCode: cut.registerCode,
      cutNumber: cut.cutNumber,
      cutDateLocal: cut.cutDateLocal,
      status: cut.status,
      paidOrdersCount: cut.paidOrdersCount,
      totalPaidAmount: cut.totalPaidAmount,
      subtotalWithoutTax: cut.subtotalWithoutTax,
      tax16Included: cut.tax16Included,
      cashTotal: cut.cashTotal,
      cardTotal: cut.cardTotal,
      transferTotal: cut.transferTotal,
      otherTotal: cut.otherTotal,
      initialFloat: cut.initialFloat,
      expectedCash: cut.expectedCash,
      countedCash: cut.countedCash,
      cashDifference: cut.cashDifference,
      currency: cut.currency,
      openedAtUtc: cut.openedAtUtc,
      closedAtUtc: cut.closedAtUtc,
      closedByName: cut.closedByName,
      handoverFromName: cut.handoverFromName,
      handoverExpectedCash: cut.handoverExpectedCash,
      handoverCountedCash: cut.handoverCountedCash,
      handoverCashDifference: cut.handoverCashDifference,
      cashInTotal: cut.cashInTotal ?? 0,
      cashOutTotal: cut.cashOutTotal ?? 0,
      movements: cut.movements ?? [],
      note: cut.note,
    };

    printCashCut(data);
  }

  async submitPayment(order: CashierOrderSummary): Promise<void> {
    if (!this.canSubmitPayment(order)) return;
    this.busyPay.set(true);
    this.error.set('');
    this.success.set('');
    try {
      const updated = await this.api.registerCashPayment(order.id, {
        method: this.selectedMethod,
        amountReceived: this.selectedMethod === 0 ? Number(this.amountReceived) : order.subtotal,
        reference: this.paymentReference.trim() || undefined,
        note: this.paymentNote.trim() || undefined,
        registerCode: this.selectedRegisterCode,
      });

      this.success.set(
        updated.status !== 'Delivered'
          ? `Cobro registrado para ${updated.orderNumber}. El pedido quedará abierto en Pedidos hasta marcarse como Entregado.`
          : `Cobro registrado para ${updated.orderNumber}. Ya puedes imprimir el ticket.`
      );
      this.orders.update(list => list.map(o => o.id === updated.id ? updated : o));
      this.dailyCut.set(await this.api.cashierDailyCut(this.cutDate, this.selectedRegisterCode));
    } catch (err: unknown) {
      const body = (err as { error?: ProblemDetails })?.error;
      this.error.set(body?.detail || body?.title || 'No se pudo registrar el cobro.');
    } finally {
      this.busyPay.set(false);
    }
  }

  async printOrderTicket(order: CashierOrderSummary): Promise<void> {
    const contact = this.contact();
    if (!this.logoDataUrl() && contact?.logoUrl) {
      try {
        const fetched = await this.api.fetchLogoDataUrl(contact.logoUrl);
        if (fetched) this.logoDataUrl.set(fetched);
      } catch {}
    }

    const logoUrl = this.logoDataUrl() || (contact?.logoUrl ? (contact.logoUrl.startsWith('http') ? contact.logoUrl : `${environment.apiBaseUrl}${contact.logoUrl.startsWith('/') ? '' : '/'}${contact.logoUrl}`) : null);

    const data: ThermalPrintData = {
      businessName: contact?.businessName || 'CatálogosQR',
      whatsAppNumber: contact?.whatsAppNumber,
      logoUrl,
      primaryColor: contact?.primaryColor || '#0d8a5b',
      catalogUrl: contact?.slug ? `${window.location.host}/${contact.slug}` : window.location.host,
      orderNumber: order.orderNumber,
      placedAt: order.paidAtUtc || order.placedAtUtc,
      status: order.paymentStatus === 'Paid' ? 'Pagado' : this.orderStatusLabel(order.status),
      customerName: order.customerName,
      customerPhone: order.customerPhone,
      fulfillmentType: order.fulfillmentType,
      tableNumber: order.tableNumber,
      deliveryAddress: order.deliveryAddress,
      notes: order.notes,
      currency: order.currency,
      subtotal: order.subtotal,
      deliveryFee: order.deliveryFee ?? 0,
      paymentMethod: order.payment ? this.methodLabel(order.payment.method) : 'Por definir',
      items: order.items.map(i => ({
        name: i.productName,
        quantity: i.quantity,
        unitPrice: i.unitPrice,
        lineTotal: i.lineTotal,
        customerNote: i.customerNote,
      })),
    };

    printTicket(data);
  }

  fulfillmentLabel(value: string): string {
    return value === 'Delivery' ? 'Domicilio' : value === 'Pickup' ? 'Recoger en tienda' : 'En mesa';
  }

  orderStatusLabel(status: string): string {
    return ({
      PendingConfirmation: 'Pendiente',
      Accepted: 'Aceptado',
      Rejected: 'Rechazado',
      Preparing: 'En preparación',
      Ready: 'Listo',
      Delivered: 'Entregado',
      Canceled: 'Cancelado'
    } as Record<string, string>)[status] ?? status;
  }

  methodLabel(method: string): string {
    return ({
      Cash: 'Efectivo',
      CardTerminal: 'Tarjeta (Terminal)',
      BankTransfer: 'Transferencia',
      Other: 'Otro'
    } as Record<string, string>)[method] ?? method;
  }
}
