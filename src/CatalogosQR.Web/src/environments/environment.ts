export const environment = {
  apiBaseUrl: 'https://scaling-volley-hardwired.ngrok-free.dev',
  /**
   * URL base pública para los enlaces y códigos QR de catálogos.
   * - Si se especifica (ej. 'https://catalogosqr-75a18.web.app' o tu túnel ngrok del frontend), se usará siempre esa URL.
   * - Si se deja vacía (''), tomará automáticamente el dominio actual en el navegador (window.location.origin).
   */
  publicCatalogBaseUrl: 'https://catalogosqr-75a18.web.app',
  /**
   * Número de WhatsApp de soporte técnico en formato internacional sin signos (ej. '5215512345678').
   * Se usa en el Centro de Ayuda cuando la búsqueda del usuario no encuentra respuesta.
   */
  supportWhatsAppNumber: '525531179893'
};
