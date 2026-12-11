# 09. Configuración del Negocio y expansiones

- **Audiencia:** Exclusivo Propietario / Administrador (`OWNER`).
- **Planes donde aplica:** Todos (`Configuración del Negocio`); expansiones activables según plan vigente (`STANDARD`, `PROFESSIONAL`, `PREMIUM`).
- **Ubicación:** **Menú → Configuración del Negocio**, **Menú → Expansiones** y **Menú → Suscripción y pagos**.

## Reglas de negocio clave
- Solo el propietario (`OWNER`) puede editar los datos del negocio o encender/apagar módulos de expansión.
- El **identificador público (`slug`)** es inmutable tras el registro para que los códigos QR impresos nunca dejen de funcionar.
- **Dirección del negocio:** puedes registrar Calle y número, Colonia/Barrio, Código postal, Ciudad/Municipio, Estado/Provincia y Referencias de ubicación (todos opcionales).
- **Redes sociales:** Facebook, Instagram y X/Twitter se muestran en el pie del catálogo público y en el PDF descargable.
- **Expansiones:** puedes encender o apagar los módulos incluidos en tu plan vigente (`Pedidos`, `Inventario`, `Caja`, `Dashboard BI` y `Clientes`) sin perder datos históricos al desactivarlos temporalmente.
- **Horarios de atención y calendario:** en la subpestaña **Horarios de atención** puedes configurar tu horario base de Lunes a Domingo (con interruptor Abierto/Cerrado) y activar la restricción para que los clientes no puedan crear pedidos fuera de horario en el catálogo público. El calendario mensual se autorrellena automáticamente con tu horario semanal y te permite hacer clic en cualquier fecha para definir un horario especial o marcarla como cerrada. Esta restricción aplica únicamente a ventas en catálogos y nunca bloquea cierres de Caja ni otros módulos internos.
- **Métodos de entrega (`Menú → Configuración del Negocio → 📦 Métodos de entrega`, exclusivo `OWNER`):** permite habilitar o deshabilitar qué modalidades estarán disponibles en el formulario de pedidos de tus catálogos públicos: **Entrega a domicilio**, **Recoger en el negocio** y **Consumo en el local** (las tres inician habilitadas por defecto). Siempre debe permanecer **al menos 1 método habilitado**. Desactivar *Entrega a domicilio* oculta esa opción y los campos de dirección/mapa/envío en el catálogo público (conservando tus tarifas guardadas por si vuelves a activarla) y no afecta pedidos históricos ya registrados.
- **Tarifas de entrega a domicilio (`Menú → Configuración del Negocio → 🛵 Configurar tarifas`, exclusivo `OWNER`):**
  1. Define si deseas **incluir el costo de entrega en el subtotal de los pedidos a domicilio** (apagado por defecto para no cobrar envío).
  2. Si lo activas, elige si prefieres **calcularlo automáticamente por distancia** o usar una **tarifa base fija**:
     - **Tarifa base fija:** capturas un monto fijo en pesos que se suma automáticamente a todos los pedidos a domicilio (no depende de la distancia ni de km).
     - **Cálculo automático por distancia (`Tarifa base + Distancia aprox. en km × Tarifa/km`):** defines tu Tarifa base, tu Tarifa/km y fijas la **ubicación exacta del negocio en el mapa** (al pulsar *Fijar ubicación en mapa*, el sistema te pregunta si deseas tomar automáticamente la dirección de *Información general → Dirección* o marcar una nueva; si faltan datos en la dirección, te pide elegir el punto en el mapa).
- **Confirmación visual en modal:** al guardar cambios en cualquiera de las 4 pestañas (*Información general*, *Horarios de atención*, *Métodos de entrega* o *Configurar tarifas*), se muestra un modal centrado de notificación (`✅ Cambios guardados`) sin necesidad de desplazarse hacia arriba.
- **Ver catálogo público:** al pulsar **↗ Ver catálogo público** en Configuración del Negocio se abre un selector con tus catálogos publicados para elegir cuál visualizar (o un aviso con enlace directo a **Menú → Catálogos** si aún no tienes ninguno publicado).

## Paso a paso

### Cómo actualizar los datos y dirección de tu negocio
1. Ve a **Menú → Configuración del Negocio → Información general**.
2. Edita nombre, WhatsApp para pedidos (formato internacional, ej. `5215512345678`), descripción, **Dirección del negocio** y redes sociales.
3. Pulsa **Guardar configuración**.

### Cómo habilitar o deshabilitar métodos de entrega (Propietario)
1. Ve a **Menú → Configuración del Negocio → 📦 Métodos de entrega**.
2. Marca o desmarca **Entrega a domicilio**, **Recoger en el negocio** y **Consumo en el local** (debe quedar al menos 1 opción habilitada).
3. Pulsa **Guardar métodos de entrega**; el formulario del catálogo público se actualizará de inmediato (si hay más de 1 modalidad activa, el cliente deberá elegir cuál desea; si solo hay 1, se preselecciona automáticamente).

### Cómo configurar tarifas de entrega a domicilio (Propietario)
1. Ve a **Menú → Configuración del Negocio → 🛵 Configurar tarifas**.
2. Activa **Incluir costo de entrega en pedidos a domicilio**.
3. Elige el modo de cálculo:
   - **Tarifa base fija:** deja desactivado el cálculo automático y captura tu **Tarifa base fija** en pesos.
   - **Automático por distancia:** activa **Calcular automáticamente el costo de envío por distancia**, ingresa tu **Tarifa base** y **Costo por kilómetro (MXN/km)**, y pulsa **📍 Fijar ubicación en mapa** (puedes aceptar usar la dirección registrada en *Información general → Dirección* o elegir otra manualmente en el mapa).
4. Revisa el ejemplo demostrativo a 3 km y pulsa **Guardar configuración de tarifas**.

### Cómo configurar horarios de atención y fechas especiales
1. Ve a **Menú → Configuración del Negocio → 🕒 Horarios de atención**.
2. Activa la casilla **Restringir pedidos en catálogos públicos fuera de horario**, define apertura/cierre de Lunes a Domingo y pulsa **Guardar horario semanal**.
3. En el **Calendario de atención**, haz clic sobre cualquier fecha específica para definir un horario distinto o marcarla como cerrada (festivos/excepciones), o pulsa **Restaurar habitual** para volver al horario semanal.

### Cómo encender o apagar módulos (Pedidos, Inventario, Caja, Dashboard BI, Clientes)
1. Ve a **Menú → Suscripción y pagos** sobre tu plan activo, marca o desmarca los módulos incluidos y pulsa **Guardar módulos**.
2. También puedes consultar el estado de cada expansión y acceder rápidamente desde **Menú → Expansiones**.

## Preguntas frecuentes
- **¿Cómo configuro el cobro de envío a domicilio por kilómetros o tarifa fija?** En **Menú → Datos del negocio → 🛵 Configurar tarifas** (exclusivo del propietario), activa **Incluir costo de entrega en pedidos a domicilio** y elige entre tarifa base fija o cálculo automático (`Tarifa base + km × Tarifa/km` fijando la ubicación de tu negocio en el mapa).
- **¿Puedo usar la misma dirección de Información general para el mapa de tarifas?** Sí. Al pulsar **Fijar ubicación en mapa**, el sistema te preguntará si deseas ubicar automáticamente la dirección de *Información general → Dirección*; si está incompleta o prefieres otro punto de salida, puedes marcarlo manualmente en el mapa.
