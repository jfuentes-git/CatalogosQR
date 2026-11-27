# Confirmación de pedido en modal

El catálogo público muestra el carrito y el formulario de confirmación dentro de una ventana modal flotante. El modal conserva el resumen de productos, cantidades, precios, total, datos del cliente, modalidad de entrega, dirección o mesa y observaciones.

Incluye un recuadro de desglose fiscal claro con **Subtotal (base sin IVA)**, **IVA (16 % incluido)** y **TOTAL**.

### Entrega a domicilio: mapa interactivo y costo de envío
- Cuando se selecciona **Entrega a domicilio (`Delivery`)**:
  - Junto al campo editable **Dirección de entrega** se incluye un botón de búsqueda que abre un modal superior con mapa interactivo (**Leaflet / OpenStreetMap** + búsqueda y geocodificación inversa **Nominatim**).
  - Si el campo de dirección está vacío al abrir el mapa, solicita automáticamente la **ubicación actual** del navegador (`navigator.geolocation`) para posicionar el pin y prellenar la dirección; el usuario puede ajustar el pin, buscar otra dirección o editar el texto libremente.
  - Debajo de la dirección se muestra el campo numérico decimal **Monto o Costo de Entrega a Domicilio** (`DeliveryFee`), que se suma en vivo al listado de conceptos (al final de los productos) y recalcula automáticamente subtotal, IVA y total.
- Al seleccionar **Consumo en el negocio (`DineIn`)** o **Recolección (`Pickup`)**, se oculta por completo la sección de dirección, mapa y costo de envío, y el backend rechaza cualquier valor de envío si la modalidad no es `Delivery`.

Al confirmar se mantienen el estado `PendingConfirmation`, la idempotencia, las validaciones, la persistencia del pedido (incluyendo `DeliveryFee`) y la apertura manual de WhatsApp con el mensaje prellenado mediante el botón de acción tematizado con el verde institucional de WhatsApp (`#25D366`) y su logotipo oficial. No se envía ningún mensaje automáticamente.

Asimismo, tras registrar el pedido, el modal ofrece la opción de «Imprimir ticket» (comprobante de venta en formato tarjeta completa de alta fidelidad con datos fiscales/no fiscales, desglose de IVA, el concepto `🛵 Entrega a domicilio` al final de la sección de artículos cuando aplica, y logotipo corporativo). La comanda de preparación (orden de trabajo) no se expone al cliente final y se gestiona exclusivamente desde el panel interno de pedidos.

El modal utiliza `dialog`, fondo atenuado, diseño responsive y estilos CSS separados. Cancelar conserva el carrito y cerrar el modal no modifica el pedido.
