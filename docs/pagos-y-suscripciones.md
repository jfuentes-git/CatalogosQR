
## Pagos automatizados Mercado Pago

Se agregaron los métodos `MercadoPagoCard` y `MercadoPagoOxxo` conservando `BankTransfer`. Los pagos automatizados se almacenan como `Pending` y se actualizan mediante el webhook `POST /api/payments/webhooks/mercadopago`, consultando el estado real en Mercado Pago antes de registrar el estado local.

Configurar fuera del repositorio:

- `MercadoPago:AccessToken`
- `MercadoPago:WebhookUrl`

La migración `MercadoPagoAutomatedPayments` agrega proveedor, identificadores externos, referencia, expiración y datos de error a `Payments`. La implementación no activa suscripciones automáticamente: la activación debe conectarse al concepto pagado y a las reglas vigentes después de validar el pago aprobado.

### Notificaciones y firma

El endpoint distingue los eventos recibidos por `topic` o `type`:

- `payment`, `payment.created` y `payment.updated` requieren `x-signature`, `x-request-id` y `MercadoPago:WebhookSecret`. La API valida la firma HMAC antes de consultar el pago y actualizar su estado.
- `merchant_order` se acepta sin firma porque Mercado Pago puede enviarlo mediante IPN y ese evento no admite la misma validación. No se procesa como pago ni activa suscripciones.
- Los eventos desconocidos se aceptan sin modificar pagos.

Para pruebas, ngrok solo expone el endpoint; la validación de firma permanece activa para eventos de pago. No se debe deshabilitar globalmente dicha validación.
