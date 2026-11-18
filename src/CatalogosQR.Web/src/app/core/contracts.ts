export interface TokenResponse { accessToken: string; expiresIn: number; refreshToken?: string; tokenType?: string; }
export interface RegisterRequest { email: string; password: string; displayName: string; businessName: string; }
export interface RegisterResult { userId: string; tenantId: string; tenantKey: string; businessSlug: string; subscriptionId: string; }
export interface CatalogSummary { id: string; name: string; slug: string; description?: string | null; status: string; publishedAtUtc?: string | null; }
export interface CategorySummary { id: string; name: string; sortOrder: number; isActive: boolean; }
export interface ProductSummary { id: string; name: string; description?: string | null; ingredients?: string | null; sku?: string | null; price: number; currency: string; status: string; categoryId?: string | null; imageIds: string[]; isReadOnly?: boolean; }
export interface PublicProductSummary { id: string; name: string; description?: string | null; ingredients?: string | null; price: number; currency: string; categoryId?: string | null; imageIds: string[]; }
export interface CatalogDesignDetails { catalogId: string; isCustomizationEnabled: boolean; canManage: boolean; themeCode: string; fontCode: string; primaryColor: string; accentColor: string; brandName?: string | null; logoId?: string | null; backgroundCode: string; }
export interface PublicCatalogDesign { brandName: string; themeCode: string; fontCode: string; primaryColor: string; accentColor: string; logoId?: string | null; backgroundCode: string; }
export interface PublicCatalog { businessName: string; catalogName: string; slug: string; categories: CategorySummary[]; products: PublicProductSummary[]; design?: PublicCatalogDesign | null; ordersEnabled: boolean; whatsAppNumber?: string | null; canPrintPdf?: boolean; }
export interface SubscriptionSummary { id: string; planCode: string; planVersion: number; status: string; startedAtUtc?: string | null; currentPeriodStartUtc?: string | null; currentPeriodEndUtc?: string | null; catalogLimit: number; categoryLimit: number; productLimit: number; effectivePlanCode?: string | null; hasPremiumAccess?: boolean; isInGracePeriod?: boolean; gracePeriodEndsAtUtc?: string | null; price?: number; currency?: string; userLimit?: number; graceDaysRemaining?: number; }
export interface PublicPlanSummary { code: string; name: string; price: number; currency: string; catalogLimit: number; categoryLimit: number; productLimit: number; userLimit: number; availableModules: string[]; }
export interface ExchangeRateSummary { baseCurrency: string; quoteCurrency: string; rate: number; rateDate: string; fetchedAtUtc: string; provider: string; isStale: boolean; }
export interface TenantInvitationResult { invitationId: string; email: string; token: string; expiresAtUtc: string; userLimit: number; activeUsers: number; }
export interface TenantInvitationAccepted { userId: string; tenantId: string; joinedAtUtc: string; }
export interface PendingTenantInvitation { invitationId: string; businessName: string; createdAtUtc: string; expiresAtUtc: string; }
export interface SubscriptionHistoryItem { id: string; subscriptionId: string; fromStatus?: string | null; toStatus?: string | null; effectiveAtUtc: string; actorUserId?: string | null; reason?: string | null; }
export interface PaymentReceipt { paymentId: string; status: string; subscriptionId: string; submittedAtUtc: string; amountUsd: number; amountMxn: number; exchangeRate: number; extendedGraceEndsAtUtc?: string | null; }
export interface CheckoutPaymentResult { paymentId: string; status: string; checkoutUrl?: string | null; externalReference?: string | null; expiresAtUtc?: string | null; }
export interface PaymentReviewItem { paymentId: string; tenantId: string; businessName: string; amount: number; currency: string; reference: string; transferDateUtc?: string | null; status: string; submittedAtUtc: string; targetPlanCode?: string; amountUsd?: number; exchangeRate?: number; exchangeRateDate?: string; selectedModules?: string; }
export interface PaymentReviewResult { paymentId: string; paymentStatus: string; subscriptionId: string; subscriptionStatus: string; subscriptionExpiresAtUtc?: string | null; }
export interface AdminSubscriptionItem { id: string; tenantId: string; businessName: string; planCode: string; status: string; startedAtUtc?: string | null; currentPeriodEndUtc?: string | null; }
export interface InventorySettingsSummary { controlStockEnabled: boolean; }
export interface InventoryItemSummary { id: string; productId: string; productName: string; sku?: string | null; quantityOnHand: number; unitCode: string; reorderLevel?: number | null; isLowStock: boolean; }
export interface InventoryMovementSummary { id: string; inventoryItemId: string; movementType: string; quantityChange: number; balanceAfter: number; occurredAtUtc: string; actorUserId?: string | null; orderId?: string | null; note?: string | null; }
export interface CreatePublicOrderPayload { customerName: string; customerPhone: string; fulfillmentType: number; deliveryAddress?: string | null; tableNumber?: string | null; notes?: string | null; items: { productId: string; quantity: number; customerNote?: string | null }[]; }
export type OrderFulfillmentType = 0 | 1 | 2;
export interface OrderItemSummary { productId: string; productName: string; sku?: string | null; quantity: number; unitPrice: number; lineTotal: number; customerNote?: string | null; }
export interface OrderSummary { id: string; orderNumber: string; status: string; customerName: string; customerPhone: string; fulfillmentType: string; deliveryAddress?: string | null; tableNumber?: string | null; notes?: string | null; currency: string; subtotal: number; placedAtUtc: string; confirmedAtUtc?: string | null; deliveredAtUtc?: string | null; statusNote?: string | null; items: OrderItemSummary[]; }
export interface PublicOrderReceipt { id: string; orderNumber: string; status: string; subtotal: number; currency: string; whatsAppNumber?: string | null; placedAtUtc: string; }
export interface BusinessNotificationSummary { id: string; orderId: string; orderNumber: string; customerName: string; status: string; createdAtUtc: string; readAtUtc?: string | null; }
export interface BusinessContactSummary { businessName: string; whatsAppNumber?: string | null; }
export interface TenantModuleSummary { moduleCode: string; moduleName: string; status: string; isAvailable: boolean; endsAtUtc?: string | null; }
export interface AdminModuleSubscriptionSummary { tenantId: string; businessName: string; moduleCode: string; moduleName: string; status: string; endsAtUtc?: string | null; reason?: string | null; hasActivePremium: boolean; currentPlanCode?: string | null; currentPlanStatus?: string | null; currentPlanEndsAtUtc?: string | null; }
export interface ProblemDetails { title?: string; detail?: string; errors?: Record<string, string[]>; }
