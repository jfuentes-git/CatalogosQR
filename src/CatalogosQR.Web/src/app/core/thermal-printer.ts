export interface ThermalPrintItem {
  name: string;
  quantity: number;
  unitPrice?: number;
  lineTotal?: number;
  customerNote?: string | null;
}

export interface ThermalPrintData {
  businessName: string;
  whatsAppNumber?: string | null;
  logoUrl?: string | null;
  primaryColor?: string | null;
  catalogUrl?: string | null;
  orderNumber: string;
  placedAt: Date | string;
  status?: string;
  customerName: string;
  customerPhone: string;
  fulfillmentType: string;
  tableNumber?: string | null;
  deliveryAddress?: string | null;
  notes?: string | null;
  currency?: string;
  subtotal?: number;
  deliveryFee?: number;
  paymentMethod?: string | null;
  items: ThermalPrintItem[];
}

function formatCurrency(amount: number | undefined, currency: string = 'MXN'): string {
  if (amount === undefined || isNaN(amount)) return '$0.00';
  return new Intl.NumberFormat('es-MX', {
    style: 'currency',
    currency: currency || 'MXN',
    minimumFractionDigits: 2,
    maximumFractionDigits: 2,
  }).format(amount);
}

function formatDate(dateInput: Date | string): string {
  const date = typeof dateInput === 'string' ? new Date(dateInput) : dateInput;
  if (isNaN(date.getTime())) return '';
  return new Intl.DateTimeFormat('es-MX', {
    year: 'numeric',
    month: '2-digit',
    day: '2-digit',
    hour: '2-digit',
    minute: '2-digit',
    hour12: false,
  }).format(date);
}

function normalizeFulfillment(type: string): string {
  const map: Record<string, string> = {
    '0': 'Envío a domicilio',
    '1': 'Recolección en tienda',
    '2': 'Consumo en el negocio',
    'Delivery': 'Envío a domicilio',
    'Pickup': 'Recolección en tienda',
    'DineIn': 'Consumo en el negocio',
  };
  return map[type] || type;
}

function escapeHtml(str: string | null | undefined): string {
  if (!str) return '';
  return str
    .replace(/&/g, '&amp;')
    .replace(/</g, '&lt;')
    .replace(/>/g, '&gt;')
    .replace(/"/g, '&quot;')
    .replace(/'/g, '&#039;');
}

function getInitials(name: string): string {
  if (!name) return 'CQ';
  const parts = name.trim().split(/\s+/).filter(Boolean);
  if (parts.length === 1) return parts[0].substring(0, 2).toUpperCase();
  return (parts[0][0] + parts[1][0]).toUpperCase();
}

function printInIsolatedFrame(title: string, bodyContent: string): void {
  let iframe = document.getElementById('thermal-print-frame') as HTMLIFrameElement | null;
  if (!iframe) {
    iframe = document.createElement('iframe');
    iframe.id = 'thermal-print-frame';
    iframe.setAttribute('style', 'position:fixed;top:-9999px;left:-9999px;width:1024px;height:768px;border:none;visibility:hidden;');
    document.body.appendChild(iframe);
  }

  const iframeDoc = iframe.contentWindow?.document;
  if (!iframeDoc) return;

  iframeDoc.open();
  iframeDoc.write(`<!DOCTYPE html>
<html lang="es">
<head>
  <meta charset="utf-8">
  <title>${escapeHtml(title)}</title>
  <style>
    @page {
      margin: 8mm;
      size: auto;
    }
    *, *::before, *::after {
      box-sizing: border-box;
      margin: 0;
      padding: 0;
    }
    html, body {
      margin: 0;
      padding: 0;
      background: #f8fafc;
      font-family: -apple-system, BlinkMacSystemFont, 'Segoe UI', Roboto, Helvetica, Arial, sans-serif;
      color: #0f172a;
      -webkit-font-smoothing: antialiased;
      -moz-osx-font-smoothing: grayscale;
      text-rendering: optimizeLegibility;
      font-size: 15px;
      line-height: 1.4;
    }
    @media print {
      body {
        background: #ffffff !important;
        padding: 0 !important;
      }
      .receipt-wrapper {
        width: 100% !important;
        max-width: 100% !important;
        margin: 0 !important;
        border: 1px solid #cbd5e1 !important;
        box-shadow: none !important;
        page-break-inside: avoid;
      }
      * {
        -webkit-print-color-adjust: exact !important;
        print-color-adjust: exact !important;
      }
    }

    .receipt-wrapper {
      width: 100%;
      max-width: 680px;
      margin: 20px auto;
      background: #ffffff;
      border: 1.5px solid #e2e8f0;
      border-radius: 26px;
      overflow: hidden;
      box-shadow: 0 10px 25px -5px rgba(0, 0, 0, 0.08), 0 8px 10px -6px rgba(0, 0, 0, 0.04);
    }

    /* HEADER BANNER */
    .receipt-header {
      padding: 26px 28px 24px;
      color: #ffffff;
      position: relative;
    }
    .header-badge-pill {
      display: inline-flex;
      align-items: center;
      background: rgba(255, 255, 255, 0.22);
      color: #ffffff;
      padding: 5px 14px;
      border-radius: 9999px;
      font-size: 12px;
      font-weight: 850;
      letter-spacing: 0.8px;
      text-transform: uppercase;
      margin-bottom: 16px;
      backdrop-filter: blur(4px);
    }
    .header-brand-row {
      display: flex;
      align-items: center;
      gap: 16px;
    }
    .brand-avatar-wrapper {
      position: relative;
      width: 68px;
      height: 68px;
      flex-shrink: 0;
    }
    .brand-avatar {
      width: 68px;
      height: 68px;
      border-radius: 50%;
      border: 3.5px solid #ffffff;
      box-shadow: 0 4px 12px rgba(0, 0, 0, 0.16);
      object-fit: cover;
      background: #ffffff;
      display: block;
    }
    .brand-avatar-fallback {
      width: 68px;
      height: 68px;
      border-radius: 50%;
      border: 3.5px solid #ffffff;
      box-shadow: 0 4px 12px rgba(0, 0, 0, 0.16);
      background: rgba(255, 255, 255, 0.28);
      color: #ffffff;
      display: flex;
      align-items: center;
      justify-content: center;
      font-size: 26px;
      font-weight: 900;
      text-transform: uppercase;
      letter-spacing: -0.5px;
    }
    .brand-info {
      flex: 1;
      min-width: 0;
    }
    .brand-name {
      font-size: 26px;
      font-weight: 900;
      line-height: 1.2;
      color: #ffffff;
      letter-spacing: -0.4px;
      word-break: break-word;
    }
    .brand-url {
      font-size: 14px;
      font-weight: 600;
      color: rgba(255, 255, 255, 0.92);
      margin-top: 3px;
      word-break: break-all;
    }

    /* BODY */
    .receipt-body {
      padding: 24px 28px 28px;
    }

    /* FOLIO & STATUS CARD */
    .folio-status-box {
      background: #f8fafc;
      border: 1.5px solid #e2e8f0;
      border-radius: 18px;
      padding: 16px 20px;
      display: flex;
      justify-content: space-between;
      align-items: center;
      gap: 16px;
      margin-bottom: 22px;
    }
    .folio-title {
      font-size: 20px;
      font-weight: 900;
      color: #0f172a;
      letter-spacing: 0.5px;
      font-family: 'Consolas', monospace;
    }
    .folio-date {
      font-size: 13.5px;
      font-weight: 600;
      color: #64748b;
      margin-top: 3px;
    }
    .status-pill {
      display: inline-flex;
      align-items: center;
      gap: 6px;
      padding: 6px 14px;
      border-radius: 9999px;
      font-size: 12.5px;
      font-weight: 850;
      text-transform: uppercase;
      letter-spacing: 0.4px;
      white-space: nowrap;
      border: 1.5px solid #059669;
      background: #ecfdf5;
      color: #059669;
    }
    .status-pill.status-pending {
      border-color: #d97706;
      background: #fffbeb;
      color: #b45309;
    }
    .status-pill.status-prep {
      border-color: #0284c7;
      background: #f0f9ff;
      color: #0369a1;
    }

    /* PROMINENT BANNER (Mesa / Modalidad) */
    .highlight-banner {
      border-radius: 14px;
      padding: 12px 16px;
      text-align: center;
      margin-bottom: 20px;
      font-size: 22px;
      font-weight: 900;
      letter-spacing: 0.5px;
    }
    .highlight-banner.table-banner {
      background: #fef3c7;
      border: 2.5px solid #f59e0b;
      color: #92400e;
    }
    .highlight-banner.delivery-banner {
      background: #f0fdf4;
      border: 2px solid #86efac;
      color: #166534;
      font-size: 17px;
    }

    /* METADATA ROWS */
    .meta-list {
      display: flex;
      flex-direction: column;
      gap: 10px;
      margin-bottom: 20px;
    }
    .meta-item {
      display: flex;
      justify-content: space-between;
      align-items: baseline;
      font-size: 14.5px;
      gap: 16px;
    }
    .meta-label {
      color: #64748b;
      font-weight: 600;
      flex-shrink: 0;
    }
    .meta-val {
      color: #0f172a;
      font-weight: 750;
      text-align: right;
      word-break: break-word;
    }
    .meta-val.bold {
      font-weight: 850;
    }

    /* DOTTED SEPARATOR */
    .receipt-dotted {
      border-top: 1.5px dashed #cbd5e1;
      margin: 18px 0;
    }

    /* ARTICLES LIST */
    .articles-header {
      display: flex;
      justify-content: space-between;
      align-items: center;
      font-size: 12.5px;
      font-weight: 850;
      color: #64748b;
      letter-spacing: 0.6px;
      text-transform: uppercase;
      padding-bottom: 8px;
    }
    .article-item {
      padding: 14px 0;
      border-bottom: 1px dashed #e2e8f0;
      display: flex;
      align-items: flex-start;
      gap: 14px;
    }
    .article-item:last-child {
      border-bottom: none;
    }
    .article-qty-badge {
      background: #ecfdf5;
      color: #059669;
      font-weight: 900;
      font-size: 15px;
      border-radius: 9px;
      padding: 5px 10px;
      min-width: 44px;
      text-align: center;
      flex-shrink: 0;
      border: 1px solid #a7f3d0;
      line-height: 1.1;
    }
    .article-qty-badge.comanda-badge {
      background: #0f172a;
      color: #ffffff;
      border: none;
      font-size: 19px;
      padding: 7px 12px;
      min-width: 52px;
    }
    .article-info {
      flex: 1;
      min-width: 0;
    }
    .article-name {
      font-size: 16.5px;
      font-weight: 850;
      color: #0f172a;
      line-height: 1.25;
      word-break: break-word;
    }
    .article-name.comanda-name {
      font-size: 18.5px;
      font-weight: 900;
    }
    .article-sub {
      font-size: 13px;
      color: #64748b;
      font-weight: 600;
      margin-top: 3px;
    }
    .article-note-box {
      margin-top: 6px;
      padding: 6px 10px;
      background: #fffbeb;
      border-left: 3.5px solid #f59e0b;
      border-radius: 0 8px 8px 0;
      font-size: 13px;
      font-weight: 750;
      color: #92400e;
      line-height: 1.3;
    }
    .article-total {
      font-size: 17px;
      font-weight: 900;
      color: #0f172a;
      text-align: right;
      flex-shrink: 0;
    }

    /* SUMMARY MINT BOX */
    .summary-card {
      background: #f0fdf4;
      border: 1.5px solid #bbf7d0;
      border-radius: 20px;
      padding: 20px 22px;
      margin-top: 22px;
    }
    .summary-card.comanda-card {
      background: #f8fafc;
      border: 1.5px solid #e2e8f0;
    }
    .summary-row {
      display: flex;
      justify-content: space-between;
      align-items: baseline;
      font-size: 14.5px;
      margin-bottom: 8px;
      color: #334155;
      font-weight: 600;
    }
    .summary-row.bold {
      font-weight: 800;
      color: #0f172a;
    }
    .summary-divider {
      border-top: 1.5px solid #dcfce7;
      margin: 12px 0;
    }
    .total-highlight-row {
      display: flex;
      justify-content: space-between;
      align-items: center;
      margin-top: 4px;
    }
    .total-label-box {
      display: flex;
      flex-direction: column;
    }
    .total-title {
      font-size: 19px;
      font-weight: 950;
      color: #0f172a;
      letter-spacing: -0.2px;
    }
    .total-currency-note {
      font-size: 12.5px;
      color: #64748b;
      font-weight: 650;
      margin-top: 2px;
    }
    .total-amount-box {
      font-size: 32px;
      font-weight: 950;
      color: #059669;
      letter-spacing: -0.5px;
      text-align: right;
    }

    /* NOTES BOX */
    .general-notes-card {
      margin-top: 18px;
      padding: 12px 16px;
      background: #f8fafc;
      border: 1.5px solid #cbd5e1;
      border-radius: 14px;
    }
    .general-notes-title {
      font-size: 12.5px;
      font-weight: 850;
      color: #475569;
      text-transform: uppercase;
      letter-spacing: 0.5px;
      margin-bottom: 4px;
    }
    .general-notes-body {
      font-size: 14px;
      font-weight: 750;
      color: #0f172a;
      line-height: 1.35;
    }

    /* FOOTER */
    .receipt-footer {
      text-align: center;
      margin-top: 24px;
      padding-top: 8px;
    }
    .footer-thanks {
      font-size: 17.5px;
      font-weight: 900;
      color: #0f172a;
      margin-bottom: 5px;
    }
    .footer-legal {
      font-size: 12px;
      font-weight: 500;
      color: #94a3b8;
      max-width: 480px;
      margin: 0 auto;
      line-height: 1.35;
    }
  </style>
</head>
<body>
  <div class="receipt-wrapper">
    ${bodyContent}
  </div>
</body>
</html>`);
  iframeDoc.close();

  // Wait for images to complete loading, then invoke native print
  const triggerPrint = () => {
    try {
      iframe?.contentWindow?.focus();
      iframe?.contentWindow?.print();
    } catch {
      window.print();
    }
  };

  const images = iframeDoc.images;
  if (images.length > 0) {
    let pending = images.length;
    let fired = false;
    const done = () => {
      if (fired) return;
      fired = true;
      setTimeout(triggerPrint, 150);
    };

    for (let i = 0; i < images.length; i++) {
      const img = images[i];
      if (img.complete) {
        pending--;
      } else {
        img.onload = () => {
          pending--;
          if (pending <= 0) done();
        };
        img.onerror = () => {
          pending--;
          if (pending <= 0) done();
        };
      }
    }
    if (pending <= 0) done();
    // Safety fallback
    setTimeout(done, 800);
  } else {
    setTimeout(triggerPrint, 250);
  }
}

/**
 * Genera e imprime la COMANDA DE PREPARACIÓN (Orden de Trabajo para cocina, barra o almacén).
 * Ocupa toda la pantalla / página, destaca mesa y cantidades grandes, incluye logo e imagen del negocio y notas.
 */
export function printComanda(order: ThermalPrintData): void {
  const fulfillment = normalizeFulfillment(order.fulfillmentType);
  const isDineIn = order.fulfillmentType === 'DineIn' || order.fulfillmentType === '2' || fulfillment.toLowerCase().includes('consumo');
  const isDelivery = order.fulfillmentType === 'Delivery' || order.fulfillmentType === '0' || fulfillment.toLowerCase().includes('domicilio');
  const totalPieces = order.items.reduce((sum, item) => sum + (item.quantity || 1), 0);
  const primaryColor = order.primaryColor || '#0d8a5b';
  const displayUrl = order.catalogUrl || (order.whatsAppNumber ? `Tel: ${order.whatsAppNumber}` : 'CatálogosQR');

  const avatarHtml = `
    <div class="brand-avatar-wrapper">
      ${order.logoUrl ? `
        <img src="${escapeHtml(order.logoUrl)}" class="brand-avatar" alt="${escapeHtml(order.businessName)}" onerror="this.style.display='none'; if(this.nextElementSibling) this.nextElementSibling.style.display='flex';" />
        <div class="brand-avatar-fallback" style="display:none;">${getInitials(order.businessName)}</div>
      ` : `
        <div class="brand-avatar-fallback">${getInitials(order.businessName)}</div>
      `}
    </div>
  `;

  const itemsHtml = order.items.map(item => `
    <div class="article-item">
      <div class="article-qty-badge comanda-badge">[ ${item.quantity} ]</div>
      <div class="article-info">
        <div class="article-name comanda-name">${escapeHtml(item.name)}</div>
        ${item.customerNote ? `
          <div class="article-note-box">
            <strong>INDICACIONES / NOTA:</strong> ${escapeHtml(item.customerNote)}
          </div>
        ` : ''}
      </div>
    </div>
  `).join('');

  const bodyHtml = `
    <!-- HEADER -->
    <div class="receipt-header" style="background:${primaryColor};">
      <div class="header-badge-pill">ORDEN DE TRABAJO · COMANDA DE PREPARACIÓN</div>
      <div class="header-brand-row">
        ${avatarHtml}
        <div class="brand-info">
          <div class="brand-name">${escapeHtml(order.businessName)}</div>
          <div class="brand-url">${escapeHtml(displayUrl)}</div>
        </div>
      </div>
    </div>

    <!-- BODY -->
    <div class="receipt-body">
      <!-- FOLIO & STATUS -->
      <div class="folio-status-box">
        <div>
          <div class="folio-title">FOLIO #${escapeHtml(order.orderNumber)}</div>
          <div class="folio-date">${formatDate(order.placedAt)} hrs</div>
        </div>
        <div>
          <span class="status-pill status-prep">• ${escapeHtml(order.status || 'EN PREPARACIÓN')}</span>
        </div>
      </div>

      <!-- PROMINENT CALLOUT -->
      ${isDineIn && order.tableNumber ? `
        <div class="highlight-banner table-banner">
          *** MESA: ${escapeHtml(order.tableNumber)} ***
        </div>
      ` : `
        <div class="highlight-banner delivery-banner">
          MODALIDAD: ${escapeHtml(fulfillment).toUpperCase()}
        </div>
      `}

      <!-- METADATA -->
      <div class="meta-list">
        <div class="meta-item">
          <span class="meta-label">Cliente:</span>
          <span class="meta-val bold">${escapeHtml(order.customerName)}</span>
        </div>
        ${order.customerPhone ? `
          <div class="meta-item">
            <span class="meta-label">Teléfono:</span>
            <span class="meta-val">${escapeHtml(order.customerPhone)}</span>
          </div>
        ` : ''}
        <div class="meta-item">
          <span class="meta-label">Modalidad:</span>
          <span class="meta-val bold">${escapeHtml(fulfillment)}</span>
        </div>
        ${isDelivery && order.deliveryAddress ? `
          <div class="meta-item" style="flex-direction:column; align-items:flex-start; gap:4px;">
            <span class="meta-label">Ubicación de entrega:</span>
            <span class="meta-val" style="text-align:left; line-height:1.35;">${escapeHtml(order.deliveryAddress)}</span>
          </div>
        ` : ''}
      </div>

      <div class="receipt-dotted"></div>

      <!-- ARTICLES -->
      <div class="articles-header">
        <span>PRODUCTOS A PREPARAR (${totalPieces} PIEZAS)</span>
        <span>CANTIDAD</span>
      </div>

      <div class="articles-list">
        ${itemsHtml}
      </div>

      <!-- SUMMARY CARD -->
      <div class="summary-card comanda-card">
        <div class="summary-row bold" style="font-size:16px;">
          <span>TOTAL DE ARTÍCULOS A PREPARAR:</span>
          <span style="font-size:18px;">${totalPieces} pza(s)</span>
        </div>
      </div>

      ${order.notes ? `
        <div class="general-notes-card">
          <div class="general-notes-title">INDICACIONES GENERALES DEL PEDIDO:</div>
          <div class="general-notes-body">${escapeHtml(order.notes)}</div>
        </div>
      ` : ''}

      <div class="receipt-footer">
        <div class="footer-thanks" style="font-size:15px; color:#64748b; letter-spacing:1px;">--- FIN DE ORDEN DE TRABAJO ---</div>
      </div>
    </div>
  `;

  printInIsolatedFrame(`Comanda #${order.orderNumber}`, bodyHtml);
}

/**
 * Genera e imprime el COMPROBANTE DE VENTA / TICKET DIGITAL.
 * Diseño moderno idéntico al comprobante de ventas con banner de color, logo del negocio,
 * desglose de IVA 16%, folio, estado, información de entrega y total destacado.
 */
export function printTicket(order: ThermalPrintData): void {
  const fulfillment = normalizeFulfillment(order.fulfillmentType);
  const isDineIn = order.fulfillmentType === 'DineIn' || order.fulfillmentType === '2' || fulfillment.toLowerCase().includes('consumo');
  const isDelivery = order.fulfillmentType === 'Delivery' || order.fulfillmentType === '0' || fulfillment.toLowerCase().includes('domicilio');
  const currency = order.currency || 'MXN';
  const totalPieces = order.items.reduce((sum, item) => sum + (item.quantity || 1), 0);
  const primaryColor = order.primaryColor || '#0d8a5b';
  const displayUrl = order.catalogUrl || (order.whatsAppNumber ? `Tel: ${order.whatsAppNumber}` : 'CatálogosQR');

  const subtotal = order.subtotal ?? 0;
  const subtotalBase = Math.round((subtotal / 1.16) * 100) / 100;
  const ivaAmount = Math.round((subtotal - subtotalBase) * 100) / 100;

  const avatarHtml = `
    <div class="brand-avatar-wrapper">
      ${order.logoUrl ? `
        <img src="${escapeHtml(order.logoUrl)}" class="brand-avatar" alt="${escapeHtml(order.businessName)}" onerror="this.style.display='none'; if(this.nextElementSibling) this.nextElementSibling.style.display='flex';" />
        <div class="brand-avatar-fallback" style="display:none;">${getInitials(order.businessName)}</div>
      ` : `
        <div class="brand-avatar-fallback">${getInitials(order.businessName)}</div>
      `}
    </div>
  `;

  const itemsHtml = order.items.map(item => {
    const lineTotal = item.lineTotal ?? ((item.unitPrice ?? 0) * item.quantity);
    return `
      <div class="article-item">
        <div class="article-qty-badge">${item.quantity}x</div>
        <div class="article-info">
          <div class="article-name">${escapeHtml(item.name)}</div>
          ${item.unitPrice !== undefined ? `
            <div class="article-sub">${item.quantity} pzs × ${formatCurrency(item.unitPrice, currency)} c/u</div>
          ` : ''}
          ${item.customerNote ? `
            <div class="article-note-box">
              <strong>Nota:</strong> ${escapeHtml(item.customerNote)}
            </div>
          ` : ''}
        </div>
        <div class="article-total">${formatCurrency(lineTotal, currency)}</div>
      </div>
    `;
  }).join('');

  const bodyHtml = `
    <!-- HEADER -->
    <div class="receipt-header" style="background:${primaryColor};">
      <div class="header-badge-pill">COMPROBANTE DE VENTA</div>
      <div class="header-brand-row">
        ${avatarHtml}
        <div class="brand-info">
          <div class="brand-name">${escapeHtml(order.businessName)}</div>
          <div class="brand-url">${escapeHtml(displayUrl)}</div>
        </div>
      </div>
    </div>

    <!-- BODY -->
    <div class="receipt-body">
      <!-- FOLIO & STATUS -->
      <div class="folio-status-box">
        <div>
          <div class="folio-title">FOLIO #${escapeHtml(order.orderNumber)}</div>
          <div class="folio-date">${formatDate(order.placedAt)} hrs</div>
        </div>
        <div>
          <span class="status-pill">• ${escapeHtml(order.status || 'PAGADO')}</span>
        </div>
      </div>

      <!-- METADATA -->
      <div class="meta-list">
        <div class="meta-item">
          <span class="meta-label">Cliente</span>
          <span class="meta-val bold">${escapeHtml(order.customerName)}${order.customerPhone ? ` · ${escapeHtml(order.customerPhone)}` : ''}</span>
        </div>
        <div class="meta-item">
          <span class="meta-label">Pago</span>
          <span class="meta-val">${escapeHtml(order.paymentMethod || 'Efectivo')}</span>
        </div>
        <div class="meta-item">
          <span class="meta-label">Entrega</span>
          <span class="meta-val bold">${escapeHtml(fulfillment)}</span>
        </div>
        ${isDineIn && order.tableNumber ? `
          <div class="meta-item">
            <span class="meta-label">Mesa</span>
            <span class="meta-val bold">Mesa #${escapeHtml(order.tableNumber)}</span>
          </div>
        ` : ''}
        ${isDelivery && order.deliveryAddress ? `
          <div class="meta-item" style="flex-direction:column; align-items:flex-start; gap:4px;">
            <span class="meta-label">Ubicación</span>
            <span class="meta-val" style="text-align:left; line-height:1.35;">${escapeHtml(order.deliveryAddress)}</span>
          </div>
        ` : ''}
      </div>

      <div class="receipt-dotted"></div>

      <!-- ARTICLES -->
      <div class="articles-header">
        <span>ARTÍCULOS (${totalPieces} PIEZAS)</span>
        <span>IMPORTE</span>
      </div>

      <div class="articles-list">
        ${itemsHtml}
        ${isDelivery ? `
          <div class="article-item">
            <div class="article-qty-badge">🛵</div>
            <div class="article-info">
              <div class="article-name">Entrega a domicilio</div>
              <div class="article-sub">Costo de envío</div>
            </div>
            <div class="article-total">${formatCurrency(order.deliveryFee ?? 0, currency)}</div>
          </div>
        ` : ''}
      </div>

      <div class="receipt-dotted"></div>

      <!-- SUMMARY MINT BOX -->
      <div class="summary-card">
        <div class="summary-row">
          <span>Subtotal (${totalPieces} piezas)</span>
          <span class="bold">${formatCurrency(subtotal, currency)}</span>
        </div>
        <div class="summary-row" style="font-size:13px; color:#64748b;">
          <span>Subtotal base (sin IVA)</span>
          <span>${formatCurrency(subtotalBase, currency)}</span>
        </div>
        <div class="summary-row" style="font-size:13px; color:#64748b;">
          <span>IVA (16% incluido)</span>
          <span>${formatCurrency(ivaAmount, currency)}</span>
        </div>

        <div class="summary-divider"></div>

        <div class="total-highlight-row">
          <div class="total-label-box">
            <span class="total-title">TOTAL PAGADO</span>
            <span class="total-currency-note">Moneda: ${currency} ($)</span>
          </div>
          <div class="total-amount-box">
            ${formatCurrency(subtotal, currency)}
          </div>
        </div>
      </div>

      ${order.notes ? `
        <div class="general-notes-card">
          <div class="general-notes-title">NOTAS DEL CLIENTE:</div>
          <div class="general-notes-body">${escapeHtml(order.notes)}</div>
        </div>
      ` : ''}

      <!-- FOOTER -->
      <div class="receipt-footer">
        <div class="footer-thanks">¡Gracias por tu compra en ${escapeHtml(order.businessName)}!</div>
        <div class="footer-legal">Comprobante simple emitido por ${escapeHtml(order.businessName)}. No es un comprobante fiscal.</div>
      </div>
    </div>
  `;

  printInIsolatedFrame(`Comprobante #${order.orderNumber}`, bodyHtml);
}


export interface CashCutPrintData {
  businessName: string;
  logoUrl?: string | null;
  primaryColor?: string;
  registerCode: string;
  cutNumber: string;
  cutDateLocal: string;
  status: string;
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
  openedAtUtc?: string | null;
  closedAtUtc?: string | null;
  closedByName?: string | null;
  handoverFromName?: string | null;
  handoverExpectedCash?: number | null;
  handoverCountedCash?: number | null;
  handoverCashDifference?: number | null;
  cashInTotal?: number;
  cashOutTotal?: number;
  movements?: { movementType: string; amount: number; reason: string; note?: string | null; occurredAtUtc: string; actorName?: string | null }[];
  note?: string | null;
}

export function printCashCut(cut: CashCutPrintData): void {
  const accentColor = cut.primaryColor || '#0d8a5b';
  const currency = cut.currency || 'MXN';
  const diff = Number(cut.cashDifference) || 0;
  const diffLabel = Math.abs(diff) < 0.01 ? 'CUADRADO' : diff > 0 ? 'SOBRANTE' : 'FALTANTE';
  const diffColor = Math.abs(diff) < 0.01 ? '#059669' : diff > 0 ? '#0369a1' : '#dc2626';

  const avatarHtml = `
    <div class="brand-avatar-wrapper">
      ${cut.logoUrl ? `
        <img src="${escapeHtml(cut.logoUrl)}" class="brand-avatar" alt="${escapeHtml(cut.businessName)}" onerror="this.style.display='none'; if(this.nextElementSibling) this.nextElementSibling.style.display='flex';" />
        <div class="brand-avatar-fallback" style="display:none;">${escapeHtml(getInitials(cut.businessName))}</div>
      ` : `
        <div class="brand-avatar-fallback">${escapeHtml(getInitials(cut.businessName))}</div>
      `}
    </div>
  `;

  const bodyHtml = `
    <div class="receipt-card" style="page-break-inside: avoid; break-inside: avoid;">
      <div class="receipt-banner" style="background: linear-gradient(135deg, ${accentColor} 0%, #153d40 100%); padding: 18px 24px;">
        ${avatarHtml}
        <div class="brand-info">
          <div class="brand-name" style="font-size: 22px;">${escapeHtml(cut.businessName)}</div>
          <div class="brand-url">Comprobante de Corte de Caja (${escapeHtml(cut.registerCode)})</div>
        </div>
      </div>

      <div class="receipt-body" style="padding: 18px 24px 20px;">
        <div class="folio-status-box" style="margin-bottom: 14px; padding: 12px 16px; page-break-inside: avoid; break-inside: avoid;">
          <div>
            <div class="folio-title" style="font-size: 18px;">${escapeHtml(cut.cutNumber)}</div>
            <div class="folio-date">Fecha: ${escapeHtml(cut.cutDateLocal)}${cut.closedAtUtc ? ' · Cerrado: ' + formatDate(cut.closedAtUtc) : ''}</div>
          </div>
          <div class="status-pill">CERRADO</div>
        </div>

        <div class="meta-list" style="gap: 6px; margin-bottom: 14px; page-break-inside: avoid; break-inside: avoid;">
          ${cut.closedByName ? `<div class="meta-item"><span class="meta-label">Cajero / Responsable</span><span class="meta-value">${escapeHtml(cut.closedByName)}</span></div>` : ''}
          ${cut.handoverFromName ? `<div class="meta-item"><span class="meta-label">Turno recibido de</span><span class="meta-value">${escapeHtml(cut.handoverFromName)}</span></div>` : ''}
          ${cut.handoverCountedCash != null ? `<div class="meta-item"><span class="meta-label">Arqueo rápido en relevo</span><span class="meta-value">Recibido ${formatCurrency(cut.handoverCountedCash, currency)} (Dif. ${(cut.handoverCashDifference ?? 0) > 0 ? '+' : ''}${formatCurrency(cut.handoverCashDifference ?? 0, currency)})</span></div>` : ''}
          <div class="meta-item"><span class="meta-label">Tickets de esta sesión</span><span class="meta-value">${cut.paidOrdersCount}</span></div>
        </div>

        <div class="section-header" style="margin-bottom: 8px;">DESGLOSE POR MÉTODO DE PAGO</div>
        <div class="summary-card" style="background:#f8fafc; border-color:#e2e8f0; margin-bottom:12px; padding:12px 16px; page-break-inside: avoid; break-inside: avoid;">
          <div class="summary-row"><span>💵 Efectivo</span><span class="bold">${formatCurrency(cut.cashTotal, currency)}</span></div>
          <div class="summary-row"><span>💳 Terminal / Tarjeta</span><span class="bold">${formatCurrency(cut.cardTotal, currency)}</span></div>
          <div class="summary-row"><span>🏦 Transferencia</span><span class="bold">${formatCurrency(cut.transferTotal, currency)}</span></div>
          <div class="summary-row"><span>🧾 Otro</span><span class="bold">${formatCurrency(cut.otherTotal, currency)}</span></div>
        </div>

        <div class="section-header" style="margin-bottom: 8px;">ARQUEO DE GAVETA (EFECTIVO)</div>
        <div class="summary-card" style="background:#f8fafc; border-color:#e2e8f0; margin-bottom:12px; padding:12px 16px; page-break-inside: avoid; break-inside: avoid;">
          <div class="summary-row"><span>Fondo inicial</span><span class="bold">${formatCurrency(cut.initialFloat, currency)}</span></div>
          <div class="summary-row"><span>(+) Cobros en efectivo</span><span class="bold">${formatCurrency(cut.cashTotal, currency)}</span></div>
          <div class="summary-row"><span>(+) Entradas de efectivo</span><span class="bold">${formatCurrency(cut.cashInTotal ?? 0, currency)}</span></div>
          <div class="summary-row"><span>(−) Retiros de efectivo</span><span class="bold">-${formatCurrency(cut.cashOutTotal ?? 0, currency)}</span></div>
          <div class="summary-row"><span>Efectivo esperado en caja</span><span class="bold">${formatCurrency(cut.expectedCash, currency)}</span></div>
          <div class="summary-row"><span>Efectivo contado físicamente</span><span class="bold">${formatCurrency(cut.countedCash, currency)}</span></div>
          <div class="summary-divider"></div>
          <div class="summary-row">
            <span class="bold">Diferencia (${diffLabel})</span>
            <span class="bold" style="color:${diffColor};">${diff > 0 ? '+' : ''}${formatCurrency(diff, currency)}</span>
          </div>
        </div>
        ${(cut.movements?.length ?? 0) > 0 ? `
          <div class="section-header" style="margin-bottom: 8px;">MOVIMIENTOS DE EFECTIVO (${cut.movements!.length})</div>
          <div class="summary-card" style="background:#f8fafc; border-color:#e2e8f0; margin-bottom:12px; padding:10px 16px; page-break-inside: avoid; break-inside: avoid;">
            ${cut.movements!.map(m => `
              <div class="summary-row" style="font-size:12px;">
                <span>${m.movementType === 'CashIn' ? '➕' : '➖'} ${escapeHtml(m.reason)}${m.note ? ` (${escapeHtml(m.note)})` : ''}</span>
                <span class="bold">${m.movementType === 'CashIn' ? '+' : '-'}${formatCurrency(m.amount, currency)}</span>
              </div>
            `).join('')}
          </div>
        ` : ''}

        <div class="summary-card" style="padding:14px 16px; page-break-inside: avoid; break-inside: avoid;">
          <div class="summary-row" style="font-size:13px; color:#64748b;">
            <span>Subtotal base (sin IVA)</span>
            <span>${formatCurrency(cut.subtotalWithoutTax, currency)}</span>
          </div>
          <div class="summary-row" style="font-size:13px; color:#64748b;">
            <span>IVA (16% incluido)</span>
            <span>${formatCurrency(cut.tax16Included, currency)}</span>
          </div>
          <div class="summary-divider"></div>
          <div class="total-highlight-row">
            <div class="total-label-box">
              <span class="total-title">TOTAL DEL CORTE</span>
              <span class="total-currency-note">Moneda: ${currency} ($)</span>
            </div>
            <div class="total-amount-box">${formatCurrency(cut.totalPaidAmount, currency)}</div>
          </div>
        </div>

        ${cut.note ? `
          <div class="general-notes-card" style="margin-top: 12px; page-break-inside: avoid; break-inside: avoid;">
            <div class="general-notes-title">OBSERVACIONES DEL CORTE:</div>
            <div class="general-notes-body">${escapeHtml(cut.note)}</div>
          </div>
        ` : ''}

        <div class="receipt-footer" style="margin-top: 14px; padding-top: 10px;">
          <div class="footer-thanks">Corte independiente generado en CatálogosQR</div>
          <div class="footer-legal">Documento de control interno para ${escapeHtml(cut.businessName)}.</div>
        </div>
      </div>
    </div>
  `;

  printInIsolatedFrame(`Corte ${cut.cutNumber}`, bodyHtml);
}
