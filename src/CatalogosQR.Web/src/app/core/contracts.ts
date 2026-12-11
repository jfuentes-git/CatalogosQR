export interface TokenResponse { accessToken: string; expiresIn: number; refreshToken?: string; tokenType?: string; }
export interface RegisterRequest { email: string; password: string; displayName: string; businessName: string; }
export interface RegisterResult { userId: string; tenantId: string; tenantKey: string; businessSlug: string; subscriptionId: string; }
export interface CatalogSummary { id: string; name: string; slug: string; description?: string | null; status: string; publishedAtUtc?: string | null; }
export interface CategorySummary { id: string; name: string; sortOrder: number; isActive: boolean; }
export interface ProductSummary { id: string; name: string; description?: string | null; ingredients?: string | null; sku?: string | null; price: number; regularPrice?: number | null; currency: string; status: string; categoryId?: string | null; imageIds: string[]; isReadOnly?: boolean; }
export interface PublicProductSummary { id: string; name: string; description?: string | null; ingredients?: string | null; price: number; regularPrice?: number | null; currency: string; categoryId?: string | null; imageIds: string[]; }
export interface CatalogDesignDetails { catalogId: string; isCustomizationEnabled: boolean; canManage: boolean; themeCode: string; fontCode: string; primaryColor: string; accentColor: string; brandName?: string | null; logoId?: string | null; backgroundCode: string; }
export interface PublicCatalogDesign { brandName: string; themeCode: string; fontCode: string; primaryColor: string; accentColor: string; logoId?: string | null; backgroundCode: string; }
export interface PublicActiveCatalogLink { name: string; slug: string; description?: string | null; }
export interface PublicDeliveryTariffConfig {
  includeDeliveryFeeInOrders: boolean;
  autoCalculateDeliveryFee: boolean;
  deliveryBaseFee?: number | null;
  deliveryFeePerKm?: number | null;
  businessLatitude?: number | null;
  businessLongitude?: number | null;
  allowDelivery?: boolean;
  allowPickup?: boolean;
  allowDineIn?: boolean;
}
export interface PublicCatalog {
  businessName: string;
  catalogName: string;
  slug: string;
  categories: CategorySummary[];
  products: PublicProductSummary[];
  design?: PublicCatalogDesign | null;
  ordersEnabled: boolean;
  whatsAppNumber?: string | null;
  canPrintPdf?: boolean;
  businessDescription?: string | null;
  facebookUrl?: string | null;
  instagramUrl?: string | null;
  twitterUrl?: string | null;
  isActive?: boolean;
  alternativeCatalogs?: PublicActiveCatalogLink[];
  operatingStatus?: PublicOperatingStatus | null;
  deliveryTariff?: PublicDeliveryTariffConfig | null;
}

export interface PublicOperatingStatus {
  isEnforced: boolean;
  isOpenNow: boolean;
  todayOpenTime?: string | null;
  todayCloseTime?: string | null;
  message?: string | null;
}
export interface SubscriptionSummary { id: string; planCode: string; planVersion: number; status: string; startedAtUtc?: string | null; currentPeriodStartUtc?: string | null; currentPeriodEndUtc?: string | null; catalogLimit: number; categoryLimit: number; productLimit: number; effectivePlanCode?: string | null; hasPremiumAccess?: boolean; isInGracePeriod?: boolean; gracePeriodEndsAtUtc?: string | null; price?: number; currency?: string; userLimit?: number; graceDaysRemaining?: number; }
export interface PublicPlanSummary { code: string; name: string; price: number; currency: string; catalogLimit: number; categoryLimit: number; productLimit: number; userLimit: number; availableModules: string[]; cashRegisterLimit?: number; customerLimit?: number; }
export interface ExchangeRateSummary { baseCurrency: string; quoteCurrency: string; rate: number; rateDate: string; fetchedAtUtc: string; provider: string; isStale: boolean; }
export interface TenantInvitationResult { invitationId: string; email: string; token: string; expiresAtUtc: string; userLimit: number; activeUsers: number; }
export interface TenantInvitationAccepted { userId: string; tenantId: string; joinedAtUtc: string; }
export interface PendingTenantInvitation { invitationId: string; businessName: string; createdAtUtc: string; expiresAtUtc: string; }
export interface SubscriptionHistoryItem { id: string; subscriptionId: string; fromStatus?: string | null; toStatus?: string | null; effectiveAtUtc: string; actorUserId?: string | null; reason?: string | null; }
export interface PaymentReceipt { paymentId: string; status: string; subscriptionId: string; submittedAtUtc: string; amountUsd: number; amountMxn: number; exchangeRate: number; extendedGraceEndsAtUtc?: string | null; }
export interface CheckoutPaymentResult { paymentId: string; status: string; checkoutUrl?: string | null; externalReference?: string | null; expiresAtUtc?: string | null; }
export interface TenantPaymentItem {
  id: string;
  amount: number;
  currency: string;
  amountUsd?: number | null;
  exchangeRate?: number | null;
  exchangeRateDate?: string | null;
  targetPlanCode?: string | null;
  selectedModules?: string | null;
  method: string;
  provider: string;
  status: string;
  submittedAtUtc: string;
  paidAtUtc?: string | null;
  reference?: string | null;
  externalPaymentId?: string | null;
  failureReason?: string | null;
  validationNote?: string | null;
}
export interface CreateMercadoPagoPayload { planCode: string; modules?: string[]; amount?: number; method: 1 | 2; payerEmail: string; concept?: string; }
export interface PaymentReviewItem { paymentId: string; tenantId: string; businessName: string; amount: number; currency: string; reference: string; transferDateUtc?: string | null; status: string; submittedAtUtc: string; targetPlanCode?: string; amountUsd?: number; exchangeRate?: number; exchangeRateDate?: string; selectedModules?: string; }
export interface PaymentReviewResult { paymentId: string; paymentStatus: string; subscriptionId: string; subscriptionStatus: string; subscriptionExpiresAtUtc?: string | null; }
export interface AdminSubscriptionItem { id: string; tenantId: string; businessName: string; planCode: string; status: string; startedAtUtc?: string | null; currentPeriodEndUtc?: string | null; }
export interface InventorySettingsSummary { controlStockEnabled: boolean; }
export interface InventoryItemSummary { id: string; productId: string; productName: string; sku?: string | null; quantityOnHand: number; quantityReserved?: number; quantityAvailable?: number; catalogNames?: string[]; unitCode: string; reorderLevel?: number | null; isLowStock: boolean; categoryId?: string | null; categoryName?: string | null; productStatus?: string; }
export interface InventoryMovementSummary { id: string; inventoryItemId: string; movementType: string; quantityChange: number; balanceAfter: number; occurredAtUtc: string; actorUserId?: string | null; orderId?: string | null; note?: string | null; }
export interface CatalogProductLinkInfo { catalogId: string; catalogName: string; categoryId?: string | null; effectivePrice: number; priceOverride?: number | null; }
export interface MasterProductSummary { id: string; name: string; description?: string | null; ingredients?: string | null; sku?: string | null; basePrice: number; currency: string; status: string; imageIds: string[]; catalogs: CatalogProductLinkInfo[]; quantityOnHand?: number | null; quantityReserved?: number | null; quantityAvailable?: number | null; unitCode?: string | null; }
export interface MasterProductListResponse { activeCount: number; limit: number; remaining?: number | null; items: MasterProductSummary[]; }
export interface RawMaterialSummary { id: string; name: string; sku?: string | null; category?: string | null; unitCode: string; quantityOnHand: number; reorderLevel?: number | null; isLowStock: boolean; unitCost?: number | null; currency: string; supplierName?: string | null; notes?: string | null; isActive: boolean; createdAtUtc: string; }
export interface RawMaterialListResponse { activeCount: number; limit: number; remaining?: number | null; items: RawMaterialSummary[]; }
export interface RawMaterialMovementSummary { id: string; rawMaterialId: string; movementType: string; quantityChange: number; balanceAfter: number; unitCostSnapshot?: number | null; occurredAtUtc: string; actorUserId?: string | null; note?: string | null; }
export interface CreatePublicOrderPayload { customerName: string; customerPhone: string; fulfillmentType: number; deliveryAddress?: string | null; deliveryFee?: number; customerLatitude?: number | null; customerLongitude?: number | null; tableNumber?: string | null; notes?: string | null; items: { productId: string; quantity: number; customerNote?: string | null }[]; }
export type OrderFulfillmentType = 0 | 1 | 2;
export interface OrderItemSummary { productId: string; productName: string; sku?: string | null; quantity: number; unitPrice: number; lineTotal: number; customerNote?: string | null; primaryImageId?: string | null; imageIds?: string[]; }
export interface OrderSummary { id: string; orderNumber: string; status: string; customerName: string; customerPhone: string; fulfillmentType: string; deliveryAddress?: string | null; tableNumber?: string | null; notes?: string | null; currency: string; subtotal: number; placedAtUtc: string; confirmedAtUtc?: string | null; deliveredAtUtc?: string | null; statusNote?: string | null; items: OrderItemSummary[]; paymentStatus?: string; paidAtUtc?: string | null; deliveryFee?: number; hasReservedStock?: boolean; deliveryDistanceKm?: number | null; }
export interface PublicOrderReceipt { id: string; orderNumber: string; status: string; subtotal: number; currency: string; whatsAppNumber?: string | null; placedAtUtc: string; deliveryFee?: number; deliveryDistanceKm?: number | null; }
export interface BusinessNotificationSummary { id: string; orderId: string; orderNumber: string; customerName: string; status: string; createdAtUtc: string; readAtUtc?: string | null; }
export interface BusinessContactSummary {
  businessName: string;
  whatsAppNumber?: string | null;
  slug?: string | null;
  description?: string | null;
  timeZoneId?: string | null;
  defaultCurrency?: string | null;
  facebookUrl?: string | null;
  instagramUrl?: string | null;
  twitterUrl?: string | null;
  logoUrl?: string | null;
  primaryColor?: string | null;
  streetAddress?: string | null;
  neighborhood?: string | null;
  city?: string | null;
  state?: string | null;
  postalCode?: string | null;
  addressReference?: string | null;
  latitude?: number | null;
  longitude?: number | null;
  includeDeliveryFeeInOrders?: boolean;
  autoCalculateDeliveryFee?: boolean;
  deliveryBaseFee?: number | null;
  deliveryFeePerKm?: number | null;
  allowDelivery?: boolean;
  allowPickup?: boolean;
  allowDineIn?: boolean;
}
export interface UpdateBusinessFulfillmentMethodsPayload {
  allowDelivery: boolean;
  allowPickup: boolean;
  allowDineIn: boolean;
}
export interface UpdateBusinessDeliveryTariffsPayload {
  includeDeliveryFeeInOrders: boolean;
  autoCalculateDeliveryFee: boolean;
  deliveryBaseFee?: number | null;
  deliveryFeePerKm?: number | null;
  latitude?: number | null;
  longitude?: number | null;
}
export interface UpdateBusinessContactPayload {
  businessName?: string;
  whatsAppNumber?: string | null;
  description?: string | null;
  facebookUrl?: string | null;
  instagramUrl?: string | null;
  twitterUrl?: string | null;
  streetAddress?: string | null;
  neighborhood?: string | null;
  city?: string | null;
  state?: string | null;
  postalCode?: string | null;
  addressReference?: string | null;
}
export interface TenantModuleSummary { moduleCode: string; moduleName: string; status: string; isAvailable: boolean; endsAtUtc?: string | null; isIncludedInPlan?: boolean; }
export type CashPaymentMethod = 0 | 1 | 2 | 3;
export interface CashPaymentSummary { id: string; orderId: string; method: string; amountDue: number; amountReceived: number; changeGiven: number; currency: string; reference?: string | null; paidAtUtc: string; cashierUserId?: string | null; note?: string | null; }
export interface CashierOrderSummary { id: string; orderNumber: string; status: string; paymentStatus: string; customerName: string; customerPhone: string; fulfillmentType: string; deliveryAddress?: string | null; tableNumber?: string | null; notes?: string | null; currency: string; subtotal: number; placedAtUtc: string; paidAtUtc?: string | null; payment?: CashPaymentSummary | null; items: OrderItemSummary[]; deliveryFee?: number; hasReservedStock?: boolean; }
export interface CashMethodBreakdown { method: string; count: number; totalAmount: number; }
export interface CashRegisterSummary {
  id: string;
  code: string;
  name: string;
  isActive: boolean;
  sortOrder: number;
  hasOpenSession: boolean;
  activeCashierName?: string | null;
}
export interface CashRegistersOverview {
  planName: string;
  registerLimit: number;
  activeRegisters: number;
  availableRegisters: number;
  registers: CashRegisterSummary[];
}
export interface CashRegisterCutSummary {
  id: string;
  registerCode: string;
  cutNumber: string;
  cutDateLocal: string;
  status: 'Open' | 'Closed' | string;
  previousCutId?: string | null;
  openedAtUtc: string;
  openedByName?: string | null;
  activeCashierUserId?: string | null;
  activeCashierName?: string | null;
  isOwnedByCurrentUser: boolean;
  handoverAtUtc?: string | null;
  handoverFromName?: string | null;
  handoverNote?: string | null;
  paidOrdersCount: number;
  totalPaidAmount: number;
  subtotalWithoutTax: number;
  tax16Included: number;
  cashTotal: number;
  cardTotal: number;
  transferTotal: number;
  otherTotal: number;
  initialFloat: number;
  expectedCash: number;
  countedCash: number;
  cashDifference: number;
  currency: string;
  closedAtUtc?: string | null;
  closedByName?: string | null;
  note?: string | null;
  handoverExpectedCash?: number | null;
  handoverCountedCash?: number | null;
  handoverCashDifference?: number | null;
  cashInTotal?: number;
  cashOutTotal?: number;
  movements?: CashRegisterMovementSummary[] | null;
}
export interface CashRegisterMovementSummary {
  id: string;
  cashRegisterCutId: string;
  registerCode: string;
  movementType: 'CashIn' | 'CashOut' | string;
  amount: number;
  reason: string;
  note?: string | null;
  currency: string;
  occurredAtUtc: string;
  actorName?: string | null;
}
export interface DailyCashCutSummary {
  dateUtc: string;
  paidOrdersCount: number;
  unpaidOrdersCount: number;
  totalPaidAmount: number;
  subtotalWithoutTax: number;
  tax16Included: number;
  totalCashReceived: number;
  totalCashChangeGiven: number;
  netCashInDrawer: number;
  byMethod: CashMethodBreakdown[];
  registerCode?: string;
  isRegisterClosed?: boolean;
  activeOpenSession?: CashRegisterCutSummary | null;
  latestClosedCut?: CashRegisterCutSummary | null;
  cutsHistory?: CashRegisterCutSummary[];
  currentSessionPaidOrdersCount?: number;
  currentSessionTotalPaidAmount?: number;
  currentSessionNetCash?: number;
  currentSessionCashInTotal?: number;
  currentSessionCashOutTotal?: number;
  currentSessionMovements?: CashRegisterMovementSummary[] | null;
}
export interface AdminModuleSubscriptionSummary { tenantId: string; businessName: string; moduleCode: string; moduleName: string; status: string; endsAtUtc?: string | null; reason?: string | null; hasActivePremium: boolean; currentPlanCode?: string | null; currentPlanStatus?: string | null; currentPlanEndsAtUtc?: string | null; }
export interface CatalogUsageSummary {
  planName: string;
  catalogsUsed: number;
  catalogLimit: number;
  catalogsRemaining?: number | null;
  categoriesUsed: number;
  categoryLimit: number;
  categoriesRemaining?: number | null;
  productsTotal: number;
  productsActive: number;
  productsArchived: number;
  productLimit: number;
  productsRemaining?: number | null;
}

export interface ProblemDetails { title?: string; detail?: string; errors?: Record<string, string[]>; }

export interface UserProfileSummary {
  userId: string;
  email: string;
  displayName: string;
  phoneNumber?: string | null;
  jobTitle?: string | null;
  tenantId?: string | null;
  businessName?: string | null;
  roleId?: string | null;
  roleCode?: string | null;
  roleName?: string | null;
  isOwner: boolean;
  isPlatformAdmin: boolean;
  isDeactivated: boolean;
  deactivatedBusinessName?: string | null;
  allowedModuleCodes: string[];
}

export interface UpdateUserProfilePayload {
  displayName: string;
  phoneNumber?: string | null;
  jobTitle?: string | null;
}

export interface ChangePasswordPayload {
  currentPassword: string;
  newPassword: string;
}

export interface TeamMemberSummary {
  userId: string;
  displayName: string;
  email: string;
  phoneNumber?: string | null;
  jobTitle?: string | null;
  roleId: string;
  roleCode: string;
  roleName: string;
  isOwner: boolean;
  isActive: boolean;
  joinedAtUtc: string;
}

export interface TeamPendingInvitationSummary {
  invitationId: string;
  email: string;
  roleId: string;
  roleName: string;
  createdAtUtc: string;
  expiresAtUtc: string;
}

export interface TeamSeatsSummary {
  planName: string;
  userLimit: number;
  activeUsers: number;
  pendingInvitations: number;
  occupiedSeats: number;
  availableSeats?: number | null;
}

export interface TeamOverviewResponse {
  seats: TeamSeatsSummary;
  members: TeamMemberSummary[];
  pendingInvitations: TeamPendingInvitationSummary[];
}

export interface TenantRoleSummary {
  roleId: string;
  code: string;
  name: string;
  isSystem: boolean;
  isOwner: boolean;
  isGeneral: boolean;
  moduleCodes: string[];
  assignedUsersCount: number;
}

export interface SaveTenantRolePayload {
  name: string;
  moduleCodes: string[];
}

export interface DailySalesPoint { date: string; label: string; revenue: number; ordersCount: number; }
export interface TopProductMetric { productId: string; productName: string; quantitySold: number; revenue: number; sharePercent: number; }
export interface BreakdownMetric { code: string; label: string; count: number; revenue: number; sharePercent: number; }
export interface PeakHourMetric { hour: number; label: string; ordersCount: number; revenue: number; }
export interface LowStockAlertItem { productId: string; productName: string; quantityOnHand: number; reorderLevel: number; unitCode: string; }
export interface DashboardInsight { severity: 'good' | 'warn' | 'info' | string; title: string; description: string; }
export interface DashboardOverviewResponse {
  range: string;
  currency: string;
  businessName: string;
  periodStartUtc: string;
  periodEndUtc: string;
  totalRevenue: number;
  revenueDeltaPercent?: number | null;
  paidRevenue: number;
  pendingPaymentRevenue: number;
  unpaidDeliveredCount: number;
  validOrdersCount: number;
  ordersDeltaPercent?: number | null;
  completedOrdersCount: number;
  canceledOrRejectedCount: number;
  completionRatePercent: number;
  averageTicket: number;
  averageTicketDeltaPercent?: number | null;
  avgItemsPerOrder: number;
  activeOrdersNowCount: number;
  uniqueCustomersCount: number;
  returningCustomersCount: number;
  returningCustomersPercent: number;
  lowStockCount: number;
  dailySales: DailySalesPoint[];
  topProducts: TopProductMetric[];
  fulfillmentBreakdown: BreakdownMetric[];
  paymentMethodBreakdown: BreakdownMetric[];
  peakHours: PeakHourMetric[];
  lowStockAlerts: LowStockAlertItem[];
  insights: DashboardInsight[];
  newCustomersCount?: number;
  averageTicketPerCustomer?: number;
  topCustomersMonth?: TopCustomerMetric[];
  atRiskCustomers?: AtRiskCustomerItem[];
  undeliveredOrdersCount?: number;
  orderStatusBreakdown?: BreakdownMetric[];
  unpaidOrdersCount?: number;
  unpaidOrderStatusBreakdown?: BreakdownMetric[];
  paidOrderStatusBreakdown?: BreakdownMetric[];
  canceledOrRejectedAmount?: number;
  canceledOrRejectedBreakdown?: BreakdownMetric[];
}

export interface TopCustomerMetric {
  customerId?: string | null;
  customerName: string;
  phone?: string | null;
  email?: string | null;
  ordersCount: number;
  totalSpent: number;
  averageTicket: number;
  lastOrderAtUtc?: string | null;
}

export interface AtRiskCustomerItem {
  customerId: string;
  customerName: string;
  phone?: string | null;
  email?: string | null;
  daysSinceLastOrder: number;
  totalOrders: number;
  lifetimeSpent: number;
}

export interface CustomerSummary {
  id: string;
  name: string;
  phone?: string | null;
  email?: string | null;
  deliveryAddress?: string | null;
  isActive: boolean;
  isGeneralPublic: boolean;
  createdAtUtc: string;
  lastOrderAtUtc?: string | null;
  ordersCount: number;
  totalSpent: number;
  tenureDays: number;
}

export interface CustomersOverviewResponse {
  customerLimit: number;
  activeCustomersCount: number;
  remainingQuota: number;
  isUnlimited: boolean;
  items: CustomerSummary[];
}

export interface SaveCustomerPayload {
  name: string;
  phone?: string | null;
  email?: string | null;
  deliveryAddress?: string | null;
}

export interface BusinessOperatingHour {
  dayOfWeek: number;
  isOpen: boolean;
  openTime: string;
  closeTime: string;
}

export interface BusinessScheduleOverride {
  id: string;
  date: string;
  isOpen: boolean;
  openTime?: string | null;
  closeTime?: string | null;
  note?: string | null;
}

export interface BusinessScheduleResponse {
  enforceOperatingHours: boolean;
  timeZoneId: string;
  weeklyHours: BusinessOperatingHour[];
  overrides: BusinessScheduleOverride[];
}

export interface SupportCitation {
  articleId: string;
  moduleLabel: string;
  title: string;
  route?: string | null;
}

export interface SupportAssistantResponse {
  answer: string;
  resolvedFromDocs: boolean;
  suggestHumanEscalation: boolean;
  citations: SupportCitation[];
}

export interface HelpAdminArticlePayload {
  id: string;
  order: string;
  moduleLabel: string;
  title: string;
  summary: string;
  planBadge: string;
  visibility: 'admin';
  route?: string | null;
  routeLabel?: string | null;
  keywords: string[];
  rules: string[];
  steps: { heading: string; items: string[] }[];
  faqs: { question: string; answer: string }[];
}

export interface HelpAccessProfile {
  isAuthenticated: boolean;
  isOwner: boolean;
  isPlatformAdmin: boolean;
  allowedArticleIds: string[];
  adminArticles: HelpAdminArticlePayload[];
}

export interface AdminPlatformAttachedUserItem {
  userId: string;
  displayName: string;
  email: string;
  phoneNumber?: string | null;
  jobTitle?: string | null;
  roleCode?: string | null;
  roleName?: string | null;
  isActive: boolean;
  joinedAtUtc?: string | null;
}

export interface AdminPlatformCustomerItem {
  userId: string;
  displayName: string;
  email: string;
  phoneNumber?: string | null;
  jobTitle?: string | null;
  isPlatformAdmin: boolean;
  tenantId?: string | null;
  businessName?: string | null;
  roleCode?: string | null;
  roleName?: string | null;
  isActive: boolean;
  joinedAtUtc?: string | null;
  attachedUsersCount: number;
  attachedUsers: AdminPlatformAttachedUserItem[];
}

export interface AdminPlatformBusinessItem {
  tenantId: string;
  name: string;
  slug: string;
  tenantStatus: string;
  ownerName?: string | null;
  ownerEmail?: string | null;
  planCode: string;
  subscriptionStatus: string;
  currentPeriodEndUtc?: string | null;
  activeCatalogs: number;
  activeProducts: number;
  activeUsers: number;
  whatsAppNumber?: string | null;
  location?: string | null;
  createdAtUtc: string;
}

export interface AdminPlatformPaymentItem {
  id: string;
  tenantId: string;
  businessName: string;
  planCode: string;
  planName: string;
  method: string;
  status: string;
  amount: number;
  currency: string;
  originalAmount?: number | null;
  originalCurrency?: string | null;
  exchangeRate?: number | null;
  reference?: string | null;
  requestedModules?: string | null;
  reviewNotes?: string | null;
  createdAtUtc: string;
  reviewedAtUtc?: string | null;
}
