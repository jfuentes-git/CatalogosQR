# Confirmación de pedido en modal

El catálogo público muestra el carrito y el formulario de confirmación dentro de una ventana modal flotante. El modal conserva el resumen de productos, cantidades, precios, total, datos del cliente, modalidad de entrega, dirección o mesa y observaciones.

Al confirmar se mantienen el estado `PendingConfirmation`, la idempotencia, las validaciones, la persistencia del pedido y la apertura manual de WhatsApp con el mensaje prellenado. No se envía ningún mensaje automáticamente.

El modal utiliza `dialog`, fondo atenuado, diseño responsive y estilos CSS separados. Cancelar conserva el carrito y cerrar el modal no modifica el pedido.
