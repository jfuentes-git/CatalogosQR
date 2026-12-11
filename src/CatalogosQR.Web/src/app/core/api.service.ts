import { Injectable, signal } from '@angular/core';
import { HttpClient, HttpHeaders } from '@angular/common/http';
import { firstValueFrom } from 'rxjs';
import { environment } from '../../environments/environment';
import {
  AdminModuleSubscriptionSummary,
  AdminPlatformBusinessItem,
  AdminPlatformCustomerItem,
  AdminPlatformPaymentItem,
  AdminSubscriptionItem,
  BusinessContactSummary,
  BusinessOperatingHour,
  BusinessScheduleOverride,
  BusinessScheduleResponse,
  CustomerSummary,
  CustomersOverviewResponse,
  SaveCustomerPayload,
  UpdateBusinessContactPayload,
  UpdateBusinessDeliveryTariffsPayload,
  UpdateBusinessFulfillmentMethodsPayload,
  BusinessNotificationSummary,
  CashierOrderSummary,
  CashRegisterCutSummary,
  CashRegisterSummary,
  CashRegistersOverview,
  CatalogDesignDetails,
  CatalogSummary,
  CatalogUsageSummary,
  CategorySummary,
  ChangePasswordPayload,
  CreatePublicOrderPayload,
  DailyCashCutSummary,
  DashboardOverviewResponse,
  SupportAssistantResponse,
  HelpAccessProfile,
  ExchangeRateSummary,
  InventoryItemSummary,
  InventoryMovementSummary,
  InventorySettingsSummary,
  OrderSummary,
  PaymentReceipt,
  CheckoutPaymentResult,
  TenantPaymentItem,
  PaymentReviewItem,
  PaymentReviewResult,
  PendingTenantInvitation,
  ProductSummary,
  PublicCatalog,
  PublicOrderReceipt,
  PublicPlanSummary,
  SaveTenantRolePayload,
  SubscriptionHistoryItem,
  SubscriptionSummary,
  TeamMemberSummary,
  TeamOverviewResponse,
  TenantInvitationAccepted,
  TenantInvitationResult,
  TenantModuleSummary,
  TenantRoleSummary,
  UpdateUserProfilePayload,
  UserProfileSummary
} from './contracts';

@Injectable({ providedIn: 'root' })
export class ApiService {
  private readonly base = environment.apiBaseUrl;
  constructor(private http: HttpClient) {}

  catalogs(): Promise<CatalogSummary[]> { return firstValueFrom(this.http.get<CatalogSummary[] | null>(`${this.base}/api/catalogs`)).then(value => value ?? []); }
  catalogUsage(): Promise<CatalogUsageSummary> { return firstValueFrom(this.http.get<CatalogUsageSummary>(`${this.base}/api/catalogs/usage`)); }
  activeBusinessCatalogs(): Promise<CatalogSummary[]> { return firstValueFrom(this.http.get<CatalogSummary[] | null>(`${this.base}/api/business/active-catalogs`)).then(value => value ?? []); }
  createCatalog(value: { name: string; slug: string; description?: string }): Promise<CatalogSummary> { return firstValueFrom(this.http.post<CatalogSummary>(`${this.base}/api/catalogs`, value)); }
  updateCatalog(id: string, value: { name: string; description?: string }): Promise<CatalogSummary> { return firstValueFrom(this.http.put<CatalogSummary>(`${this.base}/api/catalogs/${id}`, value)); }
  publishCatalog(id: string): Promise<CatalogSummary> { return firstValueFrom(this.http.post<CatalogSummary>(`${this.base}/api/catalogs/${id}/publish`, {})); }
  unpublishCatalog(id: string): Promise<CatalogSummary> { return firstValueFrom(this.http.post<CatalogSummary>(`${this.base}/api/catalogs/${id}/unpublish`, {})); }
  archiveCatalog(id: string): Promise<void> { return firstValueFrom(this.http.delete<void>(`${this.base}/api/catalogs/${id}`)); }
  categories(id: string): Promise<CategorySummary[]> { return firstValueFrom(this.http.get<CategorySummary[]>(`${this.base}/api/catalogs/${id}/categories`)); }
  createCategory(id: string, name: string): Promise<CategorySummary> { return firstValueFrom(this.http.post<CategorySummary>(`${this.base}/api/catalogs/${id}/categories`, { name, sortOrder: 0 })); }
  updateCategory(catalogId: string, categoryId: string, name: string, sortOrder: number): Promise<CategorySummary> { return firstValueFrom(this.http.put<CategorySummary>(`${this.base}/api/catalogs/${catalogId}/categories/${categoryId}`, { name, sortOrder })); }
  deactivateCategory(catalogId: string, categoryId: string): Promise<void> { return firstValueFrom(this.http.delete<void>(`${this.base}/api/catalogs/${catalogId}/categories/${categoryId}`)); }
  products(id: string): Promise<ProductSummary[]> { return firstValueFrom(this.http.get<ProductSummary[] | null>(`${this.base}/api/catalogs/${id}/products`)).then(value => value ?? []); }
  nextProductSku(): Promise<{ sku: string }> { return firstValueFrom(this.http.get<{ sku: string }>(`${this.base}/api/catalogs/next-sku`)); }
  createProduct(id: string, value: { name: string; description?: string; ingredients?: string; sku?: string | null; price: number; regularPrice?: number | null; currency: string; categoryId?: string | null }): Promise<ProductSummary> { return firstValueFrom(this.http.post<ProductSummary>(`${this.base}/api/catalogs/${id}/products`, value)); }
  updateProduct(catalogId: string, productId: string, value: { name: string; description?: string; ingredients?: string; sku?: string | null; price: number; regularPrice?: number | null; currency: string; categoryId?: string | null }): Promise<ProductSummary> { return firstValueFrom(this.http.put<ProductSummary>(`${this.base}/api/catalogs/${catalogId}/products/${productId}`, value)); }
  setPrimaryImage(productId: string, imageId: string): Promise<void> { return firstValueFrom(this.http.put<void>(`${this.base}/api/catalogs/products/${productId}/images/${imageId}/primary`, {})); }
  deleteProductImage(productId: string, imageId: string): Promise<void> { return firstValueFrom(this.http.delete<void>(`${this.base}/api/catalogs/products/${productId}/images/${imageId}`)); }
  archiveProduct(catalogId: string, productId: string): Promise<void> { return firstValueFrom(this.http.delete<void>(`${this.base}/api/catalogs/${catalogId}/products/${productId}`)); }
  uploadImage(productId: string, file: File): Promise<unknown> { const data = new FormData(); data.append('file', file); return firstValueFrom(this.http.post(`${this.base}/api/catalogs/products/${productId}/images`, data)); }
  imageBlob(id: string): Promise<Blob> { return firstValueFrom(this.http.get(this.imageUrl(id), { responseType: 'blob' })); }
  designLogoBlob(id: string): Promise<Blob> { return firstValueFrom(this.http.get(`${this.base}/api/catalogs/design-assets/${id}`, { responseType: 'blob' })); }
  async fetchLogoDataUrl(logoIdOrPath: string): Promise<string | null> {
    try {
      const id = logoIdOrPath.includes('/') ? logoIdOrPath.split('/').pop()! : logoIdOrPath;
      if (!id || id.trim() === '') return null;
      const blob = await this.designLogoBlob(id);
      return new Promise<string | null>((resolve) => {
        const reader = new FileReader();
        reader.onloadend = () => resolve(typeof reader.result === 'string' ? reader.result : null);
        reader.onerror = () => resolve(null);
        reader.readAsDataURL(blob);
      });
    } catch {
      return null;
    }
  }
  publicCatalog(slug: string): Promise<PublicCatalog> { return firstValueFrom(this.http.get<PublicCatalog>(`${this.base}/api/public/catalogs/${encodeURIComponent(slug)}`)); }
  catalogDesign(id: string): Promise<CatalogDesignDetails> { return firstValueFrom(this.http.get<CatalogDesignDetails>(`${this.base}/api/catalogs/${id}/design`)); }
  updateCatalogDesign(id: string, value: Pick<CatalogDesignDetails, 'themeCode' | 'fontCode' | 'primaryColor' | 'accentColor' | 'brandName' | 'backgroundCode'>): Promise<CatalogDesignDetails> { return firstValueFrom(this.http.put<CatalogDesignDetails>(`${this.base}/api/catalogs/${id}/design`, value)); }
  uploadCatalogLogo(id: string, file: File): Promise<{ id: string }> { const data = new FormData(); data.append('file', file); return firstValueFrom(this.http.post<{ id: string }>(`${this.base}/api/catalogs/${id}/design/logo`, data)); }
  currentSubscription(): Promise<SubscriptionSummary> { return firstValueFrom(this.http.get<SubscriptionSummary>(`${this.base}/api/subscriptions/current`)); }
  publicPlans(): Promise<PublicPlanSummary[]> { return firstValueFrom(this.http.get<PublicPlanSummary[]>(`${this.base}/api/plans/public`)); }
  exchangeRateUsdMxn(): Promise<ExchangeRateSummary> { return firstValueFrom(this.http.get<ExchangeRateSummary>(`${this.base}/api/plans/public/exchange-rate/usd-mxn`)); }
  createTenantInvitation(email: string, roleId?: string | null): Promise<TenantInvitationResult> {
    return firstValueFrom(this.http.post<TenantInvitationResult>(`${this.base}/api/tenant/invitations`, { email, roleId: roleId || null }));
  }
  pendingTenantInvitations(): Promise<PendingTenantInvitation[]> { return firstValueFrom(this.http.get<PendingTenantInvitation[]>(`${this.base}/api/tenant/invitations/pending`)); }
  acceptPendingTenantInvitation(id: string): Promise<TenantInvitationAccepted> { return firstValueFrom(this.http.post<TenantInvitationAccepted>(`${this.base}/api/tenant/invitations/pending/${id}/accept`, {})); }
  rejectPendingTenantInvitation(id: string): Promise<void> { return firstValueFrom(this.http.post<void>(`${this.base}/api/tenant/invitations/pending/${id}/reject`, {})); }
  acceptTenantInvitation(value: { token: string; email: string; displayName: string; password: string }): Promise<TenantInvitationAccepted> { return firstValueFrom(this.http.post<TenantInvitationAccepted>(`${this.base}/api/tenant/invitations/accept`, value)); }
  acceptExistingTenantInvitation(token: string): Promise<TenantInvitationAccepted> { return firstValueFrom(this.http.post<TenantInvitationAccepted>(`${this.base}/api/tenant/invitations/accept-existing`, JSON.stringify(token), { headers: new HttpHeaders({ 'Content-Type': 'application/json' }) })); }
  subscriptionHistory(): Promise<SubscriptionHistoryItem[]> { return firstValueFrom(this.http.get<SubscriptionHistoryItem[]>(`${this.base}/api/subscriptions/history`)); }
  submitTransfer(planCode: string, modules: string[], amount: number, reference: string, transferDateUtc?: string): Promise<PaymentReceipt> { return firstValueFrom(this.http.post<PaymentReceipt>(`${this.base}/api/payments/bank-transfers`, { planCode, modules, amount, reference, transferDateUtc: transferDateUtc ? new Date(`${transferDateUtc}T12:00:00`).toISOString() : null })); }
  createMercadoPagoCheckout(payload: { planCode: string; modules?: string[]; amount?: number; method: 1 | 2; payerEmail: string; concept?: string }): Promise<CheckoutPaymentResult> { return firstValueFrom(this.http.post<CheckoutPaymentResult>(`${this.base}/api/payments/mercadopago/checkout`, payload)); }
  tenantPayments(): Promise<TenantPaymentItem[]> { return firstValueFrom(this.http.get<TenantPaymentItem[] | null>(`${this.base}/api/payments/history`)).then(value => value ?? []); }
  pendingPayments(): Promise<PaymentReviewItem[]> { return firstValueFrom(this.http.get<PaymentReviewItem[]>(`${this.base}/api/payments/admin/pending`)); }
  reviewPayment(id: string, approve: boolean, note?: string): Promise<PaymentReviewResult> { return firstValueFrom(this.http.post<PaymentReviewResult>(`${this.base}/api/payments/admin/${id}/review`, { approve, note })); }
  adminSubscriptions(): Promise<AdminSubscriptionItem[]> { return firstValueFrom(this.http.get<AdminSubscriptionItem[]>(`${this.base}/api/admin/subscriptions`)); }
  changeSubscriptionStatus(id: string, status: string, reason?: string): Promise<SubscriptionSummary> { return firstValueFrom(this.http.put<SubscriptionSummary>(`${this.base}/api/admin/subscriptions/${id}/status`, { status, reason })); }
  createPublicOrder(slug: string, value: CreatePublicOrderPayload, key: string): Promise<PublicOrderReceipt> { return firstValueFrom(this.http.post<PublicOrderReceipt>(`${this.base}/api/public/catalogs/${encodeURIComponent(slug)}/orders`, value, { headers: new HttpHeaders({ 'Idempotency-Key': key }) })); }
  inventorySettings(): Promise<InventorySettingsSummary> { return firstValueFrom(this.http.get<InventorySettingsSummary>(`${this.base}/api/inventory/settings`)); }
  setControlStock(enabled: boolean): Promise<InventorySettingsSummary> { return firstValueFrom(this.http.put<InventorySettingsSummary>(`${this.base}/api/inventory/settings/control-stock`, { enabled })); }
  inventoryItems(): Promise<InventoryItemSummary[]> { return firstValueFrom(this.http.get<InventoryItemSummary[]>(`${this.base}/api/inventory/items`)); }
  configureInventoryItem(productId: string, unitCode: string, initialQuantity: number, reorderLevel: number | null): Promise<InventoryItemSummary> { return firstValueFrom(this.http.put<InventoryItemSummary>(`${this.base}/api/inventory/products/${productId}`, { unitCode, initialQuantity, reorderLevel })); }
  inventoryMovements(productId: string): Promise<InventoryMovementSummary[]> { return firstValueFrom(this.http.get<InventoryMovementSummary[]>(`${this.base}/api/inventory/products/${productId}/movements`)); }
  createInventoryMovement(productId: string, movementType: number, quantity: number, note: string): Promise<InventoryMovementSummary> { return firstValueFrom(this.http.post<InventoryMovementSummary>(`${this.base}/api/inventory/products/${productId}/movements`, { movementType, quantity, note, idempotencyKey: crypto.randomUUID() })); }
  businessContact(): Promise<BusinessContactSummary> { return firstValueFrom(this.http.get<BusinessContactSummary>(`${this.base}/api/business/contact`)); }
  updateBusinessContact(value: UpdateBusinessContactPayload): Promise<BusinessContactSummary> { return firstValueFrom(this.http.put<BusinessContactSummary>(`${this.base}/api/business/contact`, value)); }
  updateBusinessDeliveryTariffs(value: UpdateBusinessDeliveryTariffsPayload): Promise<BusinessContactSummary> { return firstValueFrom(this.http.put<BusinessContactSummary>(`${this.base}/api/business/contact/delivery-tariffs`, value)); }
  updateBusinessFulfillmentMethods(value: UpdateBusinessFulfillmentMethodsPayload): Promise<BusinessContactSummary> { return firstValueFrom(this.http.put<BusinessContactSummary>(`${this.base}/api/business/contact/fulfillment-methods`, value)); }
  updateBusinessWhatsApp(whatsAppNumber: string): Promise<BusinessContactSummary> { return this.updateBusinessContact({ whatsAppNumber }); }
  orders(): Promise<OrderSummary[]> { return firstValueFrom(this.http.get<OrderSummary[]>(`${this.base}/api/orders`)); }
  changeOrderStatus(id: string, action: 'accept' | 'reject' | 'prepare' | 'ready' | 'deliver' | 'cancel', note?: string): Promise<OrderSummary> { return firstValueFrom(this.http.post<OrderSummary>(`${this.base}/api/orders/${id}/${action}`, { note })); }
  orderNotifications(unreadOnly = false): Promise<BusinessNotificationSummary[]> { return firstValueFrom(this.http.get<BusinessNotificationSummary[]>(`${this.base}/api/orders/notifications?unreadOnly=${unreadOnly}`)); }
  markOrderNotificationRead(id: string): Promise<void> { return firstValueFrom(this.http.post<void>(`${this.base}/api/orders/notifications/${id}/read`, {})); }
  readonly activeModules = signal<TenantModuleSummary[]>([]);
  readonly modulesLoaded = signal(false);
  readonly currentProfile = signal<UserProfileSummary | null>(null);
  readonly profileLoaded = signal(false);

  isTenantOwner(): boolean {
    const profile = this.currentProfile();
    return Boolean(profile?.isOwner || profile?.isPlatformAdmin);
  }

  hasRoleModule(code: string): boolean {
    const profile = this.currentProfile();
    if (!profile) return true;
    if (profile.isOwner || profile.isPlatformAdmin) return true;
    return profile.allowedModuleCodes.some(m => m.toUpperCase() === code.toUpperCase());
  }

  hasModule(code: string): boolean {
    if (this.currentProfile()?.isPlatformAdmin) return true;
    if (code.toUpperCase() === 'CATALOGS') return this.hasRoleModule('CATALOGS');
    return this.activeModules().some(m => m.moduleCode === code && m.isAvailable) && this.hasRoleModule(code);
  }

  firstAllowedRoute(): string {
    const profile = this.currentProfile();
    if (!profile) return '/app';
    if (this.hasModule('DASHBOARD')) return '/app/dashboard';
    if (this.hasRoleModule('CATALOGS')) return '/app/catalogs';
    if (this.hasModule('ORDERS')) return '/app/orders';
    if (this.hasModule('INVENTORY')) return '/app/inventory';
    if (this.hasModule('CASHIER')) return '/app/cashier';
    return '/app/profile';
  }

  async refreshProfile(): Promise<UserProfileSummary> {
    const profile = await firstValueFrom(this.http.get<UserProfileSummary>(`${this.base}/api/profile/me`));
    this.currentProfile.set(profile);
    this.profileLoaded.set(true);
    return profile;
  }

  async updateProfile(payload: UpdateUserProfilePayload): Promise<UserProfileSummary> {
    const profile = await firstValueFrom(this.http.put<UserProfileSummary>(`${this.base}/api/profile/me`, payload));
    this.currentProfile.set(profile);
    this.profileLoaded.set(true);
    return profile;
  }

  changePassword(payload: ChangePasswordPayload): Promise<void> {
    return firstValueFrom(this.http.post<void>(`${this.base}/api/profile/change-password`, payload));
  }

  clearSessionState(): void {
    this.currentProfile.set(null);
    this.profileLoaded.set(false);
    this.activeModules.set([]);
    this.modulesLoaded.set(false);
  }

  teamOverview(): Promise<TeamOverviewResponse> {
    return firstValueFrom(this.http.get<TeamOverviewResponse>(`${this.base}/api/team`));
  }

  setTeamMemberActive(memberUserId: string, isActive: boolean): Promise<TeamMemberSummary> {
    return firstValueFrom(this.http.put<TeamMemberSummary>(`${this.base}/api/team/members/${memberUserId}/status`, { isActive }));
  }

  assignTeamMemberRole(memberUserId: string, roleId: string): Promise<TeamMemberSummary> {
    return firstValueFrom(this.http.put<TeamMemberSummary>(`${this.base}/api/team/members/${memberUserId}/role`, { roleId }));
  }

  updateTeamMemberJobTitle(memberUserId: string, jobTitle: string | null): Promise<TeamMemberSummary> {
    return firstValueFrom(this.http.put<TeamMemberSummary>(`${this.base}/api/team/members/${memberUserId}/job-title`, { jobTitle }));
  }

  transferTeamOwnership(targetUserId: string): Promise<void> {
    return firstValueFrom(this.http.post<void>(`${this.base}/api/team/transfer-ownership`, { targetUserId }));
  }

  revokeTeamInvitation(invitationId: string): Promise<void> {
    return firstValueFrom(this.http.delete<void>(`${this.base}/api/team/invitations/${invitationId}`));
  }

  teamRoles(): Promise<TenantRoleSummary[]> {
    return firstValueFrom(this.http.get<TenantRoleSummary[]>(`${this.base}/api/team/roles`));
  }

  createTeamRole(payload: SaveTenantRolePayload): Promise<TenantRoleSummary> {
    return firstValueFrom(this.http.post<TenantRoleSummary>(`${this.base}/api/team/roles`, payload));
  }

  updateTeamRole(roleId: string, payload: SaveTenantRolePayload): Promise<TenantRoleSummary> {
    return firstValueFrom(this.http.put<TenantRoleSummary>(`${this.base}/api/team/roles/${roleId}`, payload));
  }

  deleteTeamRole(roleId: string): Promise<void> {
    return firstValueFrom(this.http.delete<void>(`${this.base}/api/team/roles/${roleId}`));
  }

  seedSuggestedTeamRoles(): Promise<TenantRoleSummary[]> {
    return firstValueFrom(this.http.post<TenantRoleSummary[]>(`${this.base}/api/team/roles/suggested`, {}));
  }

  async refreshCurrentModules(): Promise<TenantModuleSummary[]> {
    const items = await firstValueFrom(this.http.get<TenantModuleSummary[]>(`${this.base}/api/modules/current`));
    this.activeModules.set(items);
    this.modulesLoaded.set(true);
    return items;
  }

  currentModules(): Promise<TenantModuleSummary[]> { return this.refreshCurrentModules(); }

  async saveCurrentModules(enabledModuleCodes: string[]): Promise<TenantModuleSummary[]> {
    const items = await firstValueFrom(this.http.put<TenantModuleSummary[]>(`${this.base}/api/modules/current`, { enabledModuleCodes }));
    this.activeModules.set(items);
    this.modulesLoaded.set(true);
    return items;
  }

  cashierOrders(paymentStatus?: 0 | 1, search?: string): Promise<CashierOrderSummary[]> {
    const params = new URLSearchParams();
    if (paymentStatus !== undefined) params.set('paymentStatus', String(paymentStatus));
    if (search && search.trim()) params.set('search', search.trim());
    const qs = params.toString();
    return firstValueFrom(this.http.get<CashierOrderSummary[]>(`${this.base}/api/cashier/orders${qs ? '?' + qs : ''}`));
  }

  registerCashPayment(orderId: string, payload: { method: number; amountReceived: number; reference?: string; note?: string; registerCode?: string }): Promise<CashierOrderSummary> {
    return firstValueFrom(this.http.post<CashierOrderSummary>(`${this.base}/api/cashier/orders/${orderId}/pay`, payload));
  }

  cashierDailyCut(date?: string, registerCode?: string): Promise<DailyCashCutSummary> {
    const params = new URLSearchParams();
    if (date) params.set('date', date);
    if (registerCode) params.set('registerCode', registerCode);
    const qs = params.toString();
    return firstValueFrom(this.http.get<DailyCashCutSummary>(`${this.base}/api/cashier/daily-cut${qs ? '?' + qs : ''}`));
  }

  openCashierSession(payload: { registerCode?: string; initialFloat: number; note?: string }): Promise<CashRegisterCutSummary> {
    return firstValueFrom(this.http.post<CashRegisterCutSummary>(`${this.base}/api/cashier/sessions/open`, payload));
  }

  handoverCashierSession(sessionId: string, payload: { note?: string; countedCash?: number }): Promise<CashRegisterCutSummary> {
    return firstValueFrom(this.http.post<CashRegisterCutSummary>(`${this.base}/api/cashier/sessions/${sessionId}/handover`, payload));
  }

  registerCashierMovement(sessionId: string, payload: { movementType: 1 | 2; amount: number; reason: string; note?: string }): Promise<import('./contracts').CashRegisterMovementSummary> {
    return firstValueFrom(this.http.post<import('./contracts').CashRegisterMovementSummary>(`${this.base}/api/cashier/sessions/${sessionId}/movements`, payload));
  }

  closeCashierDailyCut(payload: { date?: string; registerCode?: string; initialFloat: number; countedCash: number; note?: string }): Promise<CashRegisterCutSummary> {
    return firstValueFrom(this.http.post<CashRegisterCutSummary>(`${this.base}/api/cashier/daily-cut/close`, payload));
  }

  cashierRegisters(): Promise<CashRegistersOverview> {
    return firstValueFrom(this.http.get<CashRegistersOverview>(`${this.base}/api/cashier/registers`));
  }

  createCashierRegister(name: string): Promise<CashRegisterSummary> {
    return firstValueFrom(this.http.post<CashRegisterSummary>(`${this.base}/api/cashier/registers`, { name }));
  }

  updateCashierRegister(registerId: string, payload: { name: string; isActive: boolean }): Promise<CashRegisterSummary> {
    return firstValueFrom(this.http.put<CashRegisterSummary>(`${this.base}/api/cashier/registers/${registerId}`, payload));
  }

  dashboardOverview(range: 'today' | '7d' | '30d' | '90d' = '30d'): Promise<DashboardOverviewResponse> {
    return firstValueFrom(this.http.get<DashboardOverviewResponse>(`${this.base}/api/dashboard/overview?range=${encodeURIComponent(range)}`));
  }

  askSupportAssistant(question: string): Promise<SupportAssistantResponse> {
    return firstValueFrom(this.http.post<SupportAssistantResponse>(`${this.base}/api/support/ask`, { question }));
  }

  helpAccess(): Promise<HelpAccessProfile> {
    return firstValueFrom(this.http.get<HelpAccessProfile>(`${this.base}/api/help/access`));
  }

  adminPlatformCustomers(): Promise<AdminPlatformCustomerItem[]> {
    return firstValueFrom(this.http.get<AdminPlatformCustomerItem[]>(`${this.base}/api/admin/platform/customers`));
  }

  adminPlatformBusinesses(): Promise<AdminPlatformBusinessItem[]> {
    return firstValueFrom(this.http.get<AdminPlatformBusinessItem[]>(`${this.base}/api/admin/platform/businesses`));
  }

  adminPlatformPayments(): Promise<AdminPlatformPaymentItem[]> {
    return firstValueFrom(this.http.get<AdminPlatformPaymentItem[]>(`${this.base}/api/admin/platform/payments`));
  }

  customersOverview(search = '', status = 'all'): Promise<CustomersOverviewResponse> {
    const params = new URLSearchParams();
    if (search.trim()) params.set('search', search.trim());
    if (status && status !== 'all') params.set('status', status);
    const qs = params.toString();
    return firstValueFrom(this.http.get<CustomersOverviewResponse>(`${this.base}/api/customers${qs ? '?' + qs : ''}`));
  }

  createCustomer(payload: SaveCustomerPayload): Promise<CustomerSummary> {
    return firstValueFrom(this.http.post<CustomerSummary>(`${this.base}/api/customers`, payload));
  }

  updateCustomer(id: string, payload: SaveCustomerPayload): Promise<CustomerSummary> {
    return firstValueFrom(this.http.put<CustomerSummary>(`${this.base}/api/customers/${id}`, payload));
  }

  setCustomerStatus(id: string, isActive: boolean): Promise<CustomerSummary> {
    return firstValueFrom(this.http.put<CustomerSummary>(`${this.base}/api/customers/${id}/status`, { isActive }));
  }

  businessSchedule(year?: number, month?: number): Promise<BusinessScheduleResponse> {
    const params = new URLSearchParams();
    if (year) params.set('year', String(year));
    if (month) params.set('month', String(month));
    const qs = params.toString();
    return firstValueFrom(this.http.get<BusinessScheduleResponse>(`${this.base}/api/business/schedule${qs ? '?' + qs : ''}`));
  }

  saveWeeklySchedule(enforceOperatingHours: boolean, weeklyHours: BusinessOperatingHour[]): Promise<BusinessScheduleResponse> {
    return firstValueFrom(this.http.put<BusinessScheduleResponse>(`${this.base}/api/business/schedule/weekly`, { enforceOperatingHours, weeklyHours }));
  }

  saveScheduleOverride(payload: { date: string; isOpen: boolean; openTime?: string | null; closeTime?: string | null; note?: string | null }): Promise<BusinessScheduleOverride> {
    return firstValueFrom(this.http.put<BusinessScheduleOverride>(`${this.base}/api/business/schedule/overrides`, payload));
  }

  deleteScheduleOverride(date: string): Promise<void> {
    return firstValueFrom(this.http.delete<void>(`${this.base}/api/business/schedule/overrides/${encodeURIComponent(date)}`));
  }
  adminModuleSubscriptions(): Promise<AdminModuleSubscriptionSummary[]> { return firstValueFrom(this.http.get<AdminModuleSubscriptionSummary[]>(`${this.base}/api/admin/modules/subscriptions`)); }
  setAdminModuleSubscription(tenantId: string, moduleCode: string, active: boolean, reason?: string): Promise<AdminModuleSubscriptionSummary> { return firstValueFrom(this.http.put<AdminModuleSubscriptionSummary>(`${this.base}/api/admin/modules/${tenantId}/${moduleCode}`, { active, reason })); }
  userInfo(): Promise<{ email: string; isEmailConfirmed?: boolean }> {
    return firstValueFrom(this.http.get<{ email: string; isEmailConfirmed?: boolean }>(`${this.base}/api/identity/manage/info`));
  }
  getPublicCatalogBaseUrl(): string {
    const configured = (environment as { publicCatalogBaseUrl?: string }).publicCatalogBaseUrl;
    if (configured && configured.trim() !== '') {
      return configured.trim().replace(/\/+$/, '');
    }
    return typeof window !== 'undefined' ? window.location.origin : '';
  }

  qrUrl(slug: string, baseUrl?: string): string {
    const origin = baseUrl || this.getPublicCatalogBaseUrl();
    const query = origin ? `?baseUrl=${encodeURIComponent(origin)}` : '';
    return `${this.base}/api/public/catalogs/${encodeURIComponent(slug)}/qr.svg${query}`;
  }
  qrBlob(slug: string, baseUrl?: string): Promise<Blob> {
    return firstValueFrom(this.http.get(this.qrUrl(slug, baseUrl), { responseType: 'blob' }));
  }
  imageUrl(id: string): string { return `${this.base}/api/catalogs/images/${id}`; }
  designLogoUrl(id: string): string { return `${this.base}/api/catalogs/design-assets/${id}`; }

  masterProducts(): Promise<import('./contracts').MasterProductListResponse> {
    return firstValueFrom(this.http.get<import('./contracts').MasterProductListResponse>(`${this.base}/api/products`));
  }
  createMasterProduct(payload: { name: string; description?: string; ingredients?: string; sku?: string; price: number; currency: string }): Promise<import('./contracts').MasterProductSummary> {
    return firstValueFrom(this.http.post<import('./contracts').MasterProductSummary>(`${this.base}/api/products`, payload));
  }
  updateMasterProduct(productId: string, payload: { name: string; description?: string; ingredients?: string; sku?: string; price: number; currency: string; syncPriceToCatalogs?: boolean }): Promise<import('./contracts').MasterProductSummary> {
    return firstValueFrom(this.http.put<import('./contracts').MasterProductSummary>(`${this.base}/api/products/${productId}`, payload));
  }
  archiveMasterProduct(productId: string): Promise<void> {
    return firstValueFrom(this.http.delete<void>(`${this.base}/api/products/${productId}`));
  }
  linkProductToCatalog(catalogId: string, payload: { productId: string; categoryId?: string | null; priceOverride?: number | null; regularPrice?: number | null; sortOrder?: number }): Promise<ProductSummary> {
    return firstValueFrom(this.http.post<ProductSummary>(`${this.base}/api/catalogs/${catalogId}/products/link`, payload));
  }
  unlinkProductFromCatalog(catalogId: string, productId: string): Promise<void> {
    return firstValueFrom(this.http.delete<void>(`${this.base}/api/catalogs/${catalogId}/products/${productId}/link`));
  }
  rawMaterials(): Promise<import('./contracts').RawMaterialListResponse> {
    return firstValueFrom(this.http.get<import('./contracts').RawMaterialListResponse>(`${this.base}/api/raw-materials`));
  }
  createRawMaterial(payload: { name: string; sku?: string; category?: string; unitCode: string; initialQuantity: number; reorderLevel?: number | null; unitCost?: number | null; currency?: string; supplierName?: string; notes?: string }): Promise<import('./contracts').RawMaterialSummary> {
    return firstValueFrom(this.http.post<import('./contracts').RawMaterialSummary>(`${this.base}/api/raw-materials`, payload));
  }
  updateRawMaterial(id: string, payload: { name: string; sku?: string; category?: string; unitCode: string; reorderLevel?: number | null; unitCost?: number | null; currency?: string; supplierName?: string; notes?: string; isActive: boolean }): Promise<import('./contracts').RawMaterialSummary> {
    return firstValueFrom(this.http.put<import('./contracts').RawMaterialSummary>(`${this.base}/api/raw-materials/${id}`, payload));
  }
  rawMaterialMovements(id: string): Promise<import('./contracts').RawMaterialMovementSummary[]> {
    return firstValueFrom(this.http.get<import('./contracts').RawMaterialMovementSummary[]>(`${this.base}/api/raw-materials/${id}/movements`));
  }
  createRawMaterialMovement(id: string, payload: { movementType: number; quantity: number; unitCost?: number | null; note?: string }): Promise<import('./contracts').RawMaterialMovementSummary> {
    return firstValueFrom(this.http.post<import('./contracts').RawMaterialMovementSummary>(`${this.base}/api/raw-materials/${id}/movements`, payload));
  }
}
