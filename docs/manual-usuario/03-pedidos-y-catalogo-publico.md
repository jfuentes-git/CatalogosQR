# 03. Pedidos y catálogo público

- **Audiencia:** Usuarios con permiso de módulo `ORDERS` (y clientes finales en el catálogo público).
- **Planes donde aplica:** `STANDARD`, `PROFESSIONAL` y `PREMIUM` (el negocio puede encender o apagar el módulo en Expansiones).
- **Ubicación:** **Menú → Pedidos** (panel del negocio) y enlace público / código QR del catálogo.

## Reglas de negocio clave
- **Persistencia garantizada:** al confirmar un pedido en el catálogo público, primero se guarda en SQL Server con estado `PendingConfirmation` y después se ofrece el botón para abrir WhatsApp con el mensaje prellenado. **Nunca se envía automáticamente** y el pedido queda guardado aunque el cliente no envíe el mensaje.
- **Desglose fiscal:** el modal **Confirma tu pedido** muestra **Subtotal (base sin IVA)**, **IVA (16 % incluido)** y **TOTAL**.
- **Modalidades de entrega (`Menú → Configuración del Negocio → 📦 Métodos de entrega`):** el negocio decide cuáles de las 3 modalidades están activas (**Entrega a domicilio**, **Recoger en el negocio** y **Consumo en el local**; las 3 activas por defecto, con mínimo 1 requerida). En el catálogo público, si solo hay 1 habilitada se preselecciona; si hay 2 o 3 habilitadas, el cliente debe elegir explícitamente una para evitar errores entre mesa y domicilio. El servidor rechaza cualquier pedido cuya modalidad esté deshabilitada.
  - **Entrega a domicilio (`Delivery`):** el cliente ya **no captura manualmente** el costo de envío. El propietario configura en **Menú → Configuración del Negocio → Configurar tarifas** si desea incluir costo de entrega en los pedidos y en qué modalidad:
    - **Sin costo de entrega (por defecto):** no se agrega cargo de envío (`$0`).
    - **Tarifa base fija:** la dirección de entrega sigue siendo obligatoria y se suma automáticamente la tarifa fija configurada por el negocio al subtotal y al ticket (no depende de la distancia ni de km).
    - **Cálculo automático por distancia (`Tarifa base + km aprox. × Tarifa/km`):** el cliente ubica su dirección en el mapa interactivo (Leaflet/OpenStreetMap), visualiza los **km aproximados** y la tarifa resultante sumada al subtotal, y el servidor recalcula y valida el monto exacto al guardar el pedido.
  - **Recoger en el negocio (`Pickup`):** no solicita dirección ni costo de envío.
  - **Consumo en el local (`DineIn`):** solicita número de mesa obligatorio; no solicita dirección ni envío.
- **Estados operativos del pedido y transiciones permitidas:**
  1. `PendingConfirmation` (**Pendiente de confirmación**) → `Accepted`, `Rejected` o `Canceled`. *(Si el pedido ya fue cobrado en Caja, no puede rechazarse; solo puede cancelarse).*
  2. `Accepted` (**Aceptado**) → `Preparing` o `Canceled`. *(Si el control de stock está activo, aquí se reservan existencias).*
  3. `Preparing` (**En preparación**) → `Ready` o `Canceled`.
  4. `Ready` (**Listo**) → `Delivered` o `Canceled`.
  5. `Delivered` (**Entregado**) → `Canceled` *(aquí ocurre la salida física definitiva de inventario; cancelar después conserva saldo y genera aviso manual)*.
  6. `Rejected` (**Rechazado**) y `Canceled` (**Cancelado**) → estados finales (no permiten cobro).
- **Cobro anticipado:** cualquier modalidad (`Entrega a domicilio`, `Recoger en el negocio` o `Consumo en el local`) puede cobrarse en Caja desde `PendingConfirmation` hasta `Delivered`, permaneciendo el pedido abierto hasta marcarse como `Delivered`.
- **WhatsApp del negocio:** solo el propietario (`OWNER`) ve y edita la configuración del número de WhatsApp en `/app/orders`.

## Paso a paso

### Cómo realiza un pedido un cliente desde el catálogo público
1. Escanea el QR o abre el enlace `/:slug`. En cada tarjeta de producto puede pulsar **`+`** para agregar; al agregarse aparece la píldora flotante **`−  cantidad  +`** y el badge `✓` sobre la foto para sumar o restar sin deformar el catálogo, además del botón **`📝`** para capturar notas especiales del producto en un modal ligero.
2. Abre el carrito (`Carrito` o **Confirmar y enviar pedido**).
3. Captura nombre, teléfono y modalidad de entrega:
   - Si elige **Entrega a domicilio**, la dirección es siempre obligatoria. Si el negocio tiene **tarifa base fija**, se muestra sumada al subtotal; si tiene **cálculo automático por distancia**, debe pulsar **📍 Buscar** y seleccionar su ubicación en el mapa para calcular en vivo los kilómetros aproximados y la tarifa de entrega (`Tarifa base + km × Tarifa/km`), que el servidor vuelve a validar al guardar.
4. Confirma el pedido; puede imprimir su ticket o abrir WhatsApp con el resumen prellenado.

### Cómo atender un pedido en el panel
1. Ve a **Menú → Pedidos**, filtra por estado, tipo de entrega, fecha o folio/cliente y abre el pedido.
2. Revisa los productos (puedes ampliar sus fotos haciendo clic en las miniaturas), notas por producto y notas generales.
3. Imprime la **Comanda** para cocina o preparación.
4. Avanza el estado paso a paso: **Aceptar pedido** → **Comenzar preparación** → **Marcar como listo** → **Marcar entregado**.
5. Si tienes el módulo **Caja** activo, usa **Cobrar / Ticket en Caja** para ir directo al cobro de ese pedido.

## Preguntas frecuentes
- **¿Cómo resto o quito un producto del carrito desde el catálogo?** En cuanto agregas un producto aparece el control flotante **`−  cantidad  +`** directamente sobre su tarjeta (y también dentro del carrito) para sumar, restar o quitarlo por completo.
- **¿Cómo se calcula el costo de entrega a domicilio?** El cliente nunca lo escribe manualmente. Depende de la configuración que el propietario definió en **Menú → Configuración del Negocio → 🛵 Configurar tarifas**: sin envío (`$0`), tarifa base fija (no depende de km) o cálculo automático por distancia (`Tarifa base + km aprox. × Tarifa/km` usando la ubicación en el mapa).
- **¿Por qué a veces WhatsApp se abre automáticamente y otras veces muestra un modal con botón?** En escritorio, si el navegador permite ventanas emergentes, abre WhatsApp automáticamente en una nueva pestaña; en celulares/tablets o cuando el navegador bloquea pop-ups, muestra el modal **¡Pedido registrado!** con el botón directo para abrir WhatsApp sin perder el pedido ni crear bucles al regresar.
- **¿Por qué al dar clic en "Cobrar / Ticket en Caja" en un pedido previo a Entregado me aparece un aviso?** Porque puedes cobrar anticipadamente cualquier pedido desde **Pendiente de confirmación** hasta **Listo**, pero permanecerá abierto en Pedidos hasta marcarse como **Entregado** (y sus artículos se descontarán del inventario físico hasta la entrega).
- **¿Por qué puede aparecer un aviso de que no se pudo actualizar un pedido?** Ocurre principalmente si tienes el control de stock activo y algún producto aún no está dado de alta en **Menú → Inventario** o no tiene existencias disponibles suficientes al intentar aceptarlo, si otro usuario ya cambió el estado del pedido, o si intentas rechazar un pedido que ya fue cobrado (en ese caso debes usar **Cancelar pedido**, que mostrará una confirmación recordando el ajuste/reembolso manual en Caja).
- **¿Puedo cancelar un pedido ya aceptado?** Sí. Si aún no se ha entregado y tenías control de stock activo, las existencias se devuelven automáticamente.


## Validaciones adicionales en pedidos públicos
- **Dirección obligatoria en Entrega a domicilio:** tanto en pantalla como en backend es obligatorio capturar la dirección de entrega cuando el cliente elige **Entrega a domicilio**.
- **Horarios de atención:** si el negocio activó la validación de horarios en **Menú → Datos del negocio → Horarios de atención**, fuera de horario los botones de agregar productos y carrito se deshabilitan en el catálogo público y se muestra el horario del día para esperar al siguiente horario disponible.
