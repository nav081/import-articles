export interface UserDto {
  id: string;
  email: string;
  displayName: string;
  isActive: boolean;
  roles: string[];
  permissions: string[];
}

export interface AuthResponse {
  token: string;
  user: UserDto;
}

export interface ArticleImage {
  id: string;
  url: string;
  sortOrder: number;
}

export interface PriceTier {
  minQuantity: number;
  unitPriceInr: number;
}

export interface FaqItem {
  question: string;
  answer: string;
}

/**
 * One content type for articles and products. An item with price tiers is buyable on its page;
 * one without tiers is a plain article. Public responses send supplier cost inputs as 0.
 */
export interface Article {
  id: string;
  title: string;
  slug: string;
  summary: string;
  content: string;
  categoryId: string;
  categoryName: string;
  categorySlug: string;
  tags: string[];
  images: ArticleImage[];
  priceTiers: PriceTier[];
  attributes: string[];
  faqs: FaqItem[];
  supplierName: string;
  supplierLocation: string;
  hsCode: string;
  soldCount: number;
  weightKgPerUnit: number;
  cbmPerUnit: number;
  seaRatePerCbmInr: number | null;
  airRatePerKgInr: number | null;
  status: 'Draft' | 'InReview' | 'Published';
  authorId: string;
  authorName: string;
  createdAt: string;
  updatedAt: string;
  publishedAt?: string | null;
}

export interface ListResponse<T> {
  items: T[];
  total: number;
  page: number;
  pageSize: number;
}

export interface Category {
  id: string;
  name: string;
  slug: string;
  description: string;
}

export interface LandedCostLine {
  label: string;
  air: number;
  sea: number;
}

export interface LandedCostQuote {
  quantity: number;
  unitPriceInr: number;
  landedPerUnitAir: number;
  landedPerUnitSea: number;
  lines: LandedCostLine[];
  orderTotalInr: number;
}

export interface LandedCostSettings {
  inrPerCny: number;
  basicDutyPercent: number;
  swsPercentOfBasicDuty: number;
  igstPercent: number;
  insurancePercent: number;
  fixedOrderCostInr: number;
  airRatePerKgInr: number;
  seaRatePerCbmInr: number;
}

export interface CompanyInfo {
  name: string;
  tagline: string;
  address: string;
  email: string;
  phone: string;
  whatsAppNumber: string;
  gstNumber: string;
  iecCode: string;
  certificateTitle: string;
  certificateNumber: string;
  copyrightHolder: string;
  copyrightYearFrom: number;
  inrPerCny: number;
}

export interface SitemapEntry {
  path: string;
  lastModified: string;
}

export interface Sitemap {
  pages: SitemapEntry[];
  articles: SitemapEntry[];
}

export interface UserAddress {
  id: string;
  label: string;
  fullName: string;
  phone: string;
  line1: string;
  line2: string;
  city: string;
  state: string;
  pincode: string;
  isDefault: boolean;
  createdAt: string;
}

export type AddressRequest = Omit<UserAddress, 'id' | 'isDefault' | 'createdAt'> & { isDefault: boolean };

export interface Order {
  id: string;
  userId: string;
  userEmail: string;
  articleId: string;
  articleTitle: string;
  quantity: number;
  unitPrice: number;
  amount: number;
  taxPercent: number;
  taxAmount: number;
  refundAmount?: number | null;
  currency: string;
  gateway: string;
  status: OrderStatus;
  shippingAddress?: UserAddress | null;
  gatewayOrderId?: string | null;
  gatewayPaymentId?: string | null;
  createdAt: string;
  paidAt?: string | null;
  cancelledAt?: string | null;
  carrier?: string | null;
  trackingNumber?: string | null;
  shippedAt?: string | null;
  gatewayRefundId?: string | null;
  refundedAt?: string | null;
  refundRequest?: RefundRequest | null;
}

export type OrderStatus = 'Pending' | 'Paid' | 'Processing' | 'Shipped' | 'Delivered' | 'Cancelled' | 'Refunded';

/** Statuses an admin can move an order to next, mirroring OrderStatus.CanMove on the backend. Refunds go through the refund action instead. */
export const NEXT_ORDER_STATUSES: Record<OrderStatus, OrderStatus[]> = {
  Pending: ['Cancelled'],
  Paid: ['Processing', 'Cancelled'],
  Processing: ['Shipped', 'Cancelled'],
  Shipped: ['Delivered'],
  Delivered: [],
  Cancelled: [],
  Refunded: [],
};

export interface EmailSettings {
  host: string;
  port: number;
  enableSsl: boolean;
  userName: string;
  hasPassword: boolean;
  fromAddress: string;
  fromName: string;
  consoleFallback: boolean;
  ready: boolean;
  updatedAt?: string | null;
}

export interface UpdateEmailSettingsRequest {
  host: string;
  port: number;
  enableSsl: boolean;
  userName: string;
  password: string | null;
  fromAddress: string;
  fromName: string;
  consoleFallback: boolean;
}

export interface HealthStatus {
  status: string;
  api: string;
  database: string;
  checkedAt: string;
}

export interface CheckoutResult {
  type: 'redirect' | 'razorpay';
  redirectUrl?: string | null;
  gatewayOrderId?: string | null;
  keyId?: string | null;
}

export interface CheckoutResponse {
  order: Order;
  checkout: CheckoutResult;
}

export interface RoleDto {
  name: string;
  description: string;
  permissions: string[];
}

export interface PermissionDto {
  key: string;
  description: string;
}

export interface Dashboard {
  publishedArticles: number;
  articlesInReview: number;
  drafts: number;
  members: number;
  paidOrders: number;
  revenue: number;
}

export interface RefundRequest {
  status: 'Requested' | 'Rejected' | 'Refunded';
  reason: string;
  requestedAt: string;
  reviewedAt?: string | null;
  reviewNote?: string | null;
}

export interface MemberOrder {
  id: string;
  articleTitle: string;
  quantity: number;
  unitPrice: number;
  amount: number;
  currency: string;
  gateway: string;
  status: OrderStatus;
  shippingAddress?: UserAddress | null;
  carrier?: string | null;
  trackingNumber?: string | null;
  createdAt: string;
  canDownloadInvoice: boolean;
  canRequestRefund: boolean;
  refundRequest?: RefundRequest | null;
}

export interface Analytics {
  totalOrders: number;
  ordersByStatus: Record<string, number>;
  revenue: number;
  refunded: number;
  abandonedCheckouts: number;
  warnings: string[];
}

export interface AuditEntry {
  id: string;
  at: string;
  actorEmail: string;
  action: string;
  target: string;
  details: string;
}

export interface ArticleRequest {
  title: string;
  summary: string;
  content: string;
  categoryId: string;
  tags: string[];
  priceTiers: PriceTier[];
  attributes: string[];
  faqs: FaqItem[];
  supplierName: string;
  supplierLocation: string;
  hsCode: string;
  weightKgPerUnit: number;
  cbmPerUnit: number;
  seaRatePerCbmInr?: number | null;
  airRatePerKgInr?: number | null;
  soldCount: number;
}

export interface PaymentGateway {
  gateway: 'stripe' | 'razorpay' | 'paypal';
  displayName: string;
  enabled: boolean;
  supportsInr: boolean;
  supportsUsd: boolean;
  publicKey: string;
  hasSecret: boolean;
  secretHint: string;
  environment: 'sandbox' | 'live';
  ready: boolean;
  updatedAt?: string | null;
}

export interface UpdatePaymentSettingsRequest {
  enabled: boolean;
  publicKey: string | null;
  secretKey: string | null;
  environment: string | null;
}

export const Perm = {
  adminAccess: 'admin.access',
  articlesWrite: 'articles.write',
  articlesPublish: 'articles.publish',
  articlesManageAll: 'articles.manage_all',
  categoriesManage: 'categories.manage',
  landedCostManage: 'landed_cost.manage',
  ordersViewAll: 'orders.view_all',
  usersManage: 'users.manage',
  rolesManage: 'roles.manage',
  paymentsManage: 'payments.manage',
  emailManage: 'email.manage',
  ordersRefund: 'orders.refund',
  auditView: 'audit.view',
} as const;

