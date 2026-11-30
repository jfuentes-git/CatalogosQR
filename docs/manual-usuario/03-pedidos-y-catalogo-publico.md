# 03. Pedidos y catálogo público

- **Audiencia:** Usuarios con permiso de módulo `ORDERS` (y clientes finales en el catálogo público).
- **Planes donde aplica:** `STANDARD`, `PROFESSIONAL` y `PREMIUM` (el negocio puede encender o apagar el módulo en Expansiones).
- **Ubicación:** **Menú → Pedidos** (panel del negocio) y enlace público / código QR del catálogo.

## Reglas de negocio clave
- **Persistencia garantizada:** al confirmar un pedido en el catálogo público, primero se guarda en SQL Server con estado `PendingConfirmation` y después se ofrece el botón para abrir WhatsApp con el mensaje prellenado. **Nunca se envía automáticamente** y el pedido queda guardado aunque el cliente no envíe el mensaje.
- **Desglose fiscal:** el modal **Confirma tu pedido** muestra **Subtotal (base sin IVA)**, **IVA (16 % incluido)** y **TOTAL**.
- **Modalidades de entrega:**
  - **Entrega a domicilio (`Delivery`):** dirección obligatoria (editable manualmente o seleccionada desde el mapa interactivo con geolocalización automática) y campo decimal opcional **Monto o Costo de Entrega a Domicilio** (`DeliveryFee`), que se suma al total y aparece al final de los artículos y en el ticket (`🛵`).
  - **Recolección en el negocio (`Pickup`):** no solicita dirección ni costo de envío.
  - **Consumo en el negocio (`DineIn`):** solicita número de mesa obligatorio; no solicita dirección ni envío.
- **Estados operativos del pedido y transiciones permitidas:**
  1. `PendingConfirmation` (**Pendiente de confirmación**) → `Accepted`, `Rejected` o `Canceled`.
  2. `Accepted` (**Aceptado**) → `Preparing` o `Canceled`. *(Si el control de stock está activo, aquí se descuentan existencias).*
  3. `Preparing` (**En preparación**) → `Ready` o `Canceled`.
  4. `Ready` (**Listo**) → `Delivered` o `Canceled`. *(Para `Delivery` y `Pickup`, desde aquí ya se puede cobrar en Caja, quedando abierto hasta marcarse como `Delivered`).*
  5. `Delivered` (**Entregado**) → `Canceled` *(conserva saldo de inventario y genera aviso manual)*.
  6. `Rejected` (**Rechazado**) y `Canceled` (**Cancelado**) → estados finales.
- **WhatsApp del negocio:** solo el propietario (`OWNER`) ve y edita la configuración del número de WhatsApp en `/app/orders`.

## Paso a paso

### Cómo realiza un pedido un cliente desde el catálogo público
1. Escanea el QR o abre el enlace `/:slug`, elige productos, cantidades y notas por producto.
2. Abre el carrito y pulsa **Confirmar pedido**.
3. Captura nombre, teléfono y modalidad de entrega:
   - Si elige **Entrega a domicilio**, puede escribir la dirección o pulsar el botón de búsqueda para ubicarla en el mapa (detecta su ubicación actual si el campo está vacío) e ingresar el costo de envío si aplica.
4. Confirma el pedido; puede imprimir su ticket o abrir WhatsApp con el resumen prellenado.

### Cómo atender un pedido en el panel
1. Ve a **Menú → Pedidos**, filtra por estado, tipo de entrega, fecha o folio/cliente y abre el pedido.
2. Revisa los productos (puedes ampliar sus fotos haciendo clic en las miniaturas), notas por producto y notas generales.
3. Imprime la **Comanda** para cocina o preparación.
4. Avanza el estado paso a paso: **Aceptar pedido** → **Comenzar preparación** → **Marcar como listo** → **Marcar entregado**.
5. Si tienes el módulo **Caja** activo, usa **Cobrar / Ticket en Caja** para ir directo al cobro de ese pedido.

## Preguntas frecuentes
- **¿Por qué al dar clic en "Cobrar / Ticket en Caja" en un pedido Listo me aparece un aviso?** Porque los pedidos de domicilio o recolección pueden cobrarse desde **Listo**, pero permanecen abiertos en Pedidos hasta que los marques como **Entregado**.
- **¿Puedo cancelar un pedido ya aceptado?** Sí. Si aún no se ha entregado y tenías control de stock activo, las existencias se devuelven automáticamente.


## Validaciones adicionales en pedidos públicos
- **Dirección obligatoria en Entrega a domicilio:** tanto en pantalla como en backend es obligatorio capturar la dirección de entrega cuando el cliente elige **Entrega a domicilio**.
- **Horarios de atención:** si el negocio activó la validación de horarios en **Menú → Datos del negocio → Horarios de atención**, fuera de horario los botones de agregar productos y carrito se deshabilitan en el catálogo público y se muestra el horario del día para esperar al siguiente horario disponible.
