import { Injectable } from '@angular/core';
import { HttpClient, HttpHeaders } from '@angular/common/http';
import { firstValueFrom } from 'rxjs';
import { environment } from '../../environments/environment';
import { AdminModuleSubscriptionSummary, AdminSubscriptionItem, BusinessContactSummary, BusinessNotificationSummary, CatalogDesignDetails, CatalogSummary, CategorySummary, CreatePublicOrderPayload, ExchangeRateSummary, InventoryItemSummary, InventoryMovementSummary, InventorySettingsSummary, OrderSummary, PaymentReceipt, CheckoutPaymentResult, PaymentReviewItem, PaymentReviewResult, PendingTenantInvitation, ProductSummary, PublicCatalog, PublicOrderReceipt, PublicPlanSummary, SubscriptionHistoryItem, SubscriptionSummary, TenantInvitationAccepted, TenantInvitationResult, TenantModuleSummary } from './contracts';

@Injectable({ providedIn: 'root' })
export class ApiService {
  private readonly base = environment.apiBaseUrl;
  constructor(private http: HttpClient) {}

  catalogs(): Promise<CatalogSummary[]> { return firstValueFrom(this.http.get<CatalogSummary[] | null>(`${this.base}/api/catalogs`)).then(value => value ?? []); }
  createCatalog(value: { name: string; slug: string; description?: string }): Promise<CatalogSummary> { return firstValueFrom(this.http.post<CatalogSummary>(`${this.base}/api/catalogs`, value)); }
  updateCatalog(id: string, value: { name: string; description?: string }): Promise<CatalogSummary> { return firstValueFrom(this.http.put<CatalogSummary>(`${this.base}/api/catalogs/${id}`, value)); }
  publishCatalog(id: string): Promise<CatalogSummary> { return firstValueFrom(this.http.post<CatalogSummary>(`${this.base}/api/catalogs/${id}/publish`, {})); }
  archiveCatalog(id: string): Promise<void> { return firstValueFrom(this.http.delete<void>(`${this.base}/api/catalogs/${id}`)); }
  categories(id: string): Promise<CategorySummary[]> { return firstValueFrom(this.http.get<CategorySummary[]>(`${this.base}/api/catalogs/${id}/categories`)); }
  createCategory(id: string, name: string): Promise<CategorySummary> { return firstValueFrom(this.http.post<CategorySummary>(`${this.base}/api/catalogs/${id}/categories`, { name, sortOrder: 0 })); }
  updateCategory(catalogId: string, categoryId: string, name: string, sortOrder: number): Promise<CategorySummary> { return firstValueFrom(this.http.put<CategorySummary>(`${this.base}/api/catalogs/${catalogId}/categories/${categoryId}`, { name, sortOrder })); }
  deactivateCategory(catalogId: string, categoryId: string): Promise<void> { return firstValueFrom(this.http.delete<void>(`${this.base}/api/catalogs/${catalogId}/categories/${categoryId}`)); }
  products(id: string): Promise<ProductSummary[]> { return firstValueFrom(this.http.get<ProductSummary[] | null>(`${this.base}/api/catalogs/${id}/products`)).then(value => value ?? []); }
  createProduct(id: string, value: { name: string; description?: string; ingredients?: string; price: number; currency: string; categoryId?: string | null }): Promise<ProductSummary> { return firstValueFrom(this.http.post<ProductSummary>(`${this.base}/api/catalogs/${id}/products`, value)); }
  updateProduct(catalogId: string, productId: string, value: { name: string; description?: string; ingredients?: string; price: number; currency: string; categoryId?: string | null }): Promise<ProductSummary> { return firstValueFrom(this.http.put<ProductSummary>(`${this.base}/api/catalogs/${catalogId}/products/${productId}`, value)); }
  setPrimaryImage(productId: string, imageId: string): Promise<void> { return firstValueFrom(this.http.put<void>(`${this.base}/api/catalogs/products/${productId}/images/${imageId}/primary`, {})); }
  archiveProduct(catalogId: string, productId: string): Promise<void> { return firstValueFrom(this.http.delete<void>(`${this.base}/api/catalogs/${catalogId}/products/${productId}`)); }
  uploadImage(productId: string, file: File): Promise<unknown> { const data = new FormData(); data.append('file', file); return firstValueFrom(this.http.post(`${this.base}/api/catalogs/products/${productId}/images`, data)); }
  imageBlob(id: string): Promise<Blob> { return firstValueFrom(this.http.get(this.imageUrl(id), { responseType: 'blob' })); }
  designLogoBlob(id: string): Promise<Blob> { return firstValueFrom(this.http.get(`${this.base}/api/catalogs/design-assets/${id}`, { responseType: 'blob' })); }
  publicCatalog(slug: string): Promise<PublicCatalog> { return firstValueFrom(this.http.get<PublicCatalog>(`${this.base}/api/public/catalogs/${encodeURIComponent(slug)}`)); }
  catalogDesign(id: string): Promise<CatalogDesignDetails> { return firstValueFrom(this.http.get<CatalogDesignDetails>(`${this.base}/api/catalogs/${id}/design`)); }
  updateCatalogDesign(id: string, value: Pick<CatalogDesignDetails, 'themeCode' | 'fontCode' | 'primaryColor' | 'accentColor' | 'brandName' | 'backgroundCode'>): Promise<CatalogDesignDetails> { return firstValueFrom(this.http.put<CatalogDesignDetails>(`${this.base}/api/catalogs/${id}/design`, value)); }
  uploadCatalogLogo(id: string, file: File): Promise<{ id: string }> { const data = new FormData(); data.append('file', file); return firstValueFrom(this.http.post<{ id: string }>(`${this.base}/api/catalogs/${id}/design/logo`, data)); }
  currentSubscription(): Promise<SubscriptionSummary> { return firstValueFrom(this.http.get<SubscriptionSummary>(`${this.base}/api/subscriptions/current`)); }
  publicPlans(): Promise<PublicPlanSummary[]> { return firstValueFrom(this.http.get<PublicPlanSummary[]>(`${this.base}/api/plans/public`)); }
  exchangeRateUsdMxn(): Promise<ExchangeRateSummary> { return firstValueFrom(this.http.get<ExchangeRateSummary>(`${this.base}/api/plans/public/exchange-rate/usd-mxn`)); }
  createTenantInvitation(email: string): Promise<TenantInvitationResult> { return firstValueFrom(this.http.post<TenantInvitationResult>(`${this.base}/api/tenant/invitations`, { email })); }
  pendingTenantInvitations(): Promise<PendingTenantInvitation[]> { return firstValueFrom(this.http.get<PendingTenantInvitation[]>(`${this.base}/api/tenant/invitations/pending`)); }
  acceptPendingTenantInvitation(id: string): Promise<TenantInvitationAccepted> { return firstValueFrom(this.http.post<TenantInvitationAccepted>(`${this.base}/api/tenant/invitations/pending/${id}/accept`, {})); }
  rejectPendingTenantInvitation(id: string): Promise<void> { return firstValueFrom(this.http.post<void>(`${this.base}/api/tenant/invitations/pending/${id}/reject`, {})); }
  acceptTenantInvitation(value: { token: string; email: string; displayName: string; password: string }): Promise<TenantInvitationAccepted> { return firstValueFrom(this.http.post<TenantInvitationAccepted>(`${this.base}/api/tenant/invitations/accept`, value)); }
  acceptExistingTenantInvitation(token: string): Promise<TenantInvitationAccepted> { return firstValueFrom(this.http.post<TenantInvitationAccepted>(`${this.base}/api/tenant/invitations/accept-existing`, JSON.stringify(token), { headers: new HttpHeaders({ 'Content-Type': 'application/json' }) })); }
  subscriptionHistory(): Promise<SubscriptionHistoryItem[]> { return firstValueFrom(this.http.get<SubscriptionHistoryItem[]>(`${this.base}/api/subscriptions/history`)); }
  submitTransfer(planCode: string, modules: string[], amount: number, reference: string, transferDateUtc?: string): Promise<PaymentReceipt> { return firstValueFrom(this.http.post<PaymentReceipt>(`${this.base}/api/payments/bank-transfers`, { planCode, modules, amount, reference, transferDateUtc: transferDateUtc ? new Date(`${transferDateUtc}T12:00:00`).toISOString() : null })); }
  createMercadoPagoCheckout(amount: number, concept: string, method: 1 | 2, payerEmail: string): Promise<CheckoutPaymentResult> { return firstValueFrom(this.http.post<CheckoutPaymentResult>(`${this.base}/api/payments/mercadopago/checkout`, { amount, concept, method, payerEmail })); }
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
  updateBusinessWhatsApp(whatsAppNumber: string): Promise<BusinessContactSummary> { return firstValueFrom(this.http.put<BusinessContactSummary>(`${this.base}/api/business/contact`, { whatsAppNumber })); }
  orders(): Promise<OrderSummary[]> { return firstValueFrom(this.http.get<OrderSummary[]>(`${this.base}/api/orders`)); }
  changeOrderStatus(id: string, action: 'accept' | 'reject' | 'prepare' | 'ready' | 'deliver' | 'cancel', note?: string): Promise<OrderSummary> { return firstValueFrom(this.http.post<OrderSummary>(`${this.base}/api/orders/${id}/${action}`, { note })); }
  orderNotifications(unreadOnly = false): Promise<BusinessNotificationSummary[]> { return firstValueFrom(this.http.get<BusinessNotificationSummary[]>(`${this.base}/api/orders/notifications?unreadOnly=${unreadOnly}`)); }
  markOrderNotificationRead(id: string): Promise<void> { return firstValueFrom(this.http.post<void>(`${this.base}/api/orders/notifications/${id}/read`, {})); }
  currentModules(): Promise<TenantModuleSummary[]> { return firstValueFrom(this.http.get<TenantModuleSummary[]>(`${this.base}/api/modules/current`)); }
  adminModuleSubscriptions(): Promise<AdminModuleSubscriptionSummary[]> { return firstValueFrom(this.http.get<AdminModuleSubscriptionSummary[]>(`${this.base}/api/admin/modules/subscriptions`)); }
  setAdminModuleSubscription(tenantId: string, moduleCode: string, active: boolean, reason?: string): Promise<AdminModuleSubscriptionSummary> { return firstValueFrom(this.http.put<AdminModuleSubscriptionSummary>(`${this.base}/api/admin/modules/${tenantId}/${moduleCode}`, { active, reason })); }
  qrUrl(slug: string): string { return `${this.base}/api/public/catalogs/${encodeURIComponent(slug)}/qr.svg`; }
  imageUrl(id: string): string { return `${this.base}/api/catalogs/images/${id}`; }
  designLogoUrl(id: string): string { return `${this.base}/api/catalogs/design-assets/${id}`; }
}
