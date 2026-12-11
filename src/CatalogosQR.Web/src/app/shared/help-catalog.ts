import { HelpAdminArticlePayload, PublicPlanSummary } from '../core/contracts';

export type HelpVisibility = 'public' | 'authenticated' | 'admin';
export type HelpAudience = 'all' | 'public_and_owner' | 'owner' | 'module' | 'admin';
export type HelpModuleCode = 'CATALOGS' | 'ORDERS' | 'INVENTORY' | 'CASHIER' | 'DASHBOARD' | 'CUSTOMERS';

export interface HelpFaqItem {
  question: string;
  answer: string;
}

export interface HelpArticle {
  id: string;
  order: string;
  moduleLabel: string;
  title: string;
  summary: string;
  planBadge: string;
  visibility: HelpVisibility;
  audience: HelpAudience;
  requiredModule?: HelpModuleCode;
  route?: string;
  routeLabel?: string;
  relatedIds?: string[];
  keywords: string[];
  rules: string[];
  steps: { heading: string; items: string[] }[];
  faqs: HelpFaqItem[];
}

export interface HelpSearchResult {
  article: HelpArticle;
  score: number;
  matchedFaqs: HelpFaqItem[];
}

export interface HelpSearchOutcome {
  kind: 'idle' | 'exact' | 'closest' | 'none';
  results: HelpSearchResult[];
}

export interface HelpVisibilityContext {
  isAuthenticated: boolean;
  isOwner: boolean;
  isPlatformAdmin: boolean;
  hasModule: (code: HelpModuleCode) => boolean;
  serverAllowedIds?: ReadonlySet<string> | null;
}

export interface ContextualHelpTarget {
  label: string;
  primaryArticleId: string;
  secondaryArticleIds: string[];
}

export const HELP_ARTICLES: HelpArticle[] = [
  {
    id: 'cuenta-y-acceso',
    order: '01',
    moduleLabel: 'Cuenta y acceso',
    title: 'Registro, inicio de sesión, perfil y contraseña',
    summary: 'Cómo crear tu cuenta gratis, iniciar sesión, aceptar una invitación a un negocio y administrar tu perfil o contraseña.',
    planBadge: 'Todos los planes',
    visibility: 'public',
    audience: 'all',
    route: '/app/profile',
    routeLabel: 'Ir a Mi perfil',
    relatedIds: ['catalogos-y-productos', 'planes-pagos-y-gracia'],
    keywords: [
      'login', 'loguearse', 'iniciar sesion', 'entrar', 'acceso', 'cuenta', 'registro', 'registrarme',
      'crear cuenta', 'contrasena', 'password', 'olvide', 'clave', 'perfil', 'telefono', 'puesto',
      'invitacion', 'aceptar', 'desactivado', 'bloqueado', 'cerrar sesion'
    ],
    rules: [
      'Al registrarte se crea automáticamente el espacio de tu negocio en el plan Gratis, sin tarjeta de crédito.',
      'Cada usuario solo puede pertenecer de forma activa a un negocio a la vez.',
      'La contraseña requiere mínimo 10 caracteres, incluyendo mayúscula, minúscula y número.',
      'Un usuario desactivado por el propietario no puede iniciar sesión, salvo que tenga una invitación pendiente de otro negocio.',
      'El correo electrónico en Mi perfil es de solo lectura.'
    ],
    steps: [
      {
        heading: 'Cómo crear tu cuenta',
        items: [
          'En la página principal pulsa «Crear cuenta» o «Empezar gratis».',
          'Captura tu nombre, el nombre de tu negocio, tu correo electrónico y una contraseña segura de al menos 10 caracteres.',
          'Al confirmar, se crea tu negocio en el plan Gratis y ya puedes iniciar sesión.'
        ]
      },
      {
        heading: 'Cómo iniciar sesión',
        items: [
          'En la pantalla principal pulsa «Iniciar sesión», escribe tu correo y contraseña y haz clic en «Iniciar sesión».',
          'Al entrar verás «Menú → Resumen» y únicamente las opciones habilitadas para tu rol y plan.'
        ]
      },
      {
        heading: 'Cómo aceptar una invitación',
        items: [
          'Abre el enlace de un solo uso que te envió el propietario de tu negocio.',
          'Si eres nuevo, captura tu nombre y crea una contraseña segura. Si ya tienes cuenta, pulsa «¿Ya tienes cuenta? Iniciar sesión →» y acéptala desde tu panel.'
        ]
      },
      {
        heading: 'Cómo cambiar tu contraseña o datos de perfil',
        items: [
          'Ve a «Menú → Mi perfil» (o haz clic en tu nombre en la esquina superior derecha).',
          'Edita tu nombre, teléfono o puesto, o cambia tu contraseña ingresando la actual y la nueva.'
        ]
      }
    ],
    faqs: [
      {
        question: '¿Cómo creo una cuenta?',
        answer: 'Entra a la pantalla de registro («Crear cuenta»), escribe tu nombre, el nombre de tu negocio, tu correo y una contraseña de al menos 10 caracteres (con mayúscula y número). Tu negocio inicia inmediatamente en el plan Gratis.'
      },
      {
        question: '¿Cómo inicio sesión?',
        answer: 'Pulsa «Iniciar sesión» desde la página principal, ingresa tu correo y contraseña registrados y accederás al panel de tu negocio.'
      },
      {
        question: '¿Qué hago si olvidé mi contraseña?',
        answer: 'En la pantalla de «Iniciar sesión» haz clic en «¿Olvidaste tu contraseña?», ingresa tu correo registrado y recibirás un enlace seguro para definir una nueva contraseña. Si ya tienes sesión iniciada, también puedes cambiarla desde «Menú → Mi perfil».'
      },
      {
        question: '¿Por qué dice que mi cuenta fue desactivada?',
        answer: 'El propietario del negocio desactivó tu acceso. Contacta al administrador para reactivarte o acepta una invitación de otro negocio.'
      },
      {
        question: '¿Por qué no veo todos los módulos en mi menú izquierdo?',
        answer: 'Tu menú muestra únicamente los módulos incluidos en el plan vigente, activos en el negocio y autorizados para tu rol.'
      }
    ]
  },
  {
    id: 'catalogos-y-productos',
    order: '02',
    moduleLabel: 'Catálogos',
    title: 'Crear catálogos, personalizar diseño, publicar y código QR',
    summary: 'Cómo crear tu primer catálogo digital, personalizar colores, tipografía y logotipo, publicarlo y compartir tu código QR.',
    planBadge: 'Todos los planes (PDF en pagados)',
    visibility: 'public',
    audience: 'module',
    requiredModule: 'CATALOGS',
    route: '/app/catalogs',
    routeLabel: 'Ir a Catálogos',
    relatedIds: ['productos-y-categorias', 'pedidos-y-catalogo-publico'],
    keywords: [
      'catalogo', 'catalogos', 'crear catalogo', 'diseno', 'personalizar', 'colores', 'tipografia',
      'logo', 'logotipo', 'tema', 'fondo', 'fondos', 'marcos', 'marcos editoriales', 'temporada', 'primavera', 'verano', 'otono', 'invierno',
      'qr', 'codigo qr', 'descargar qr', 'compartir', 'enlace',
      'publicar', 'despublicar', 'borrador', 'pausar', 'pdf', 'imprimir catalogo', 'limite'
    ],
    rules: [
      'Límites por plan: Gratis (1 catálogo, 1 categoría, 5 productos), Estándar (1, 10, 100), Profesional (3, 20, 500) y Premium (ilimitados).',
      'La personalización digital (colores, tipografía, logotipo, temas y fondos) está disponible en todos los planes desde Gratis (edición exclusiva del propietario).',
      'El código QR apunta al enlace público permanente de tu catálogo; si editas productos o precios, el mismo QR se actualiza al instante sin reimprimirlo.',
      'Despublicar un catálogo lo pasa a borrador sin perder productos ni imágenes.',
      'La exportación/impresión en PDF está habilitada en planes pagados (si regresas a Gratis conservas la excepción para imprimir el catálogo existente sin ampliarlo).'
    ],
    steps: [
      {
        heading: 'Cómo crear tu primer catálogo',
        items: [
          'Ve a «Menú → Catálogos» y pulsa «Nuevo catálogo».',
          'Asigna un nombre y descripción opcional, y guarda para abrir el editor del catálogo.'
        ]
      },
      {
        heading: 'Cómo personalizar el diseño del catálogo',
        items: [
          'Dentro del editor del catálogo, abre la sección de diseño digital (disponible para el propietario desde el plan Gratis).',
          'Elige tema, paleta de colores, tipografía, logotipo y filtra el «Fondo del catálogo» por categoría (Primavera, Verano, Otoño, Invierno, Marcos editoriales, Texturas, Gastronomía o Belleza); guarda los cambios para verlos al instante en el catálogo público.'
        ]
      },
      {
        heading: 'Cómo publicar, pausar o archivar un catálogo',
        items: [
          'Dentro del catálogo, pulsa «Publicar catálogo» para habilitar el enlace público y usa «Ver catálogo», «Compartir enlace» o «Ver QR» para descargarlo.',
          'Si deseas pausarlo temporalmente sin perder productos ni fotos, pulsa «Despublicar» (pasa a Borrador y el QR muestra un aviso con tus catálogos activos).',
          'Los catálogos no se borran físicamente para preservar tu historial de pedidos y ventas: si ya no lo usarás, puedes archivarlo para quitarlo de tu lista activa y liberar su espacio en el límite de tu plan.'
        ]
      }
    ],
    faqs: [
      {
        question: '¿Cómo creo un catálogo?',
        answer: 'Ingresa a «Menú → Catálogos», haz clic en «Nuevo catálogo», captura el nombre y guarda. Desde ahí podrás agregar categorías, productos y personalizar el diseño.'
      },
      {
        question: '¿Cómo elimino o pauso un catálogo?',
        answer: 'Por integridad del historial de pedidos y ventas, un catálogo no se borra físicamente de la base de datos. Puedes «Despublicarlo» para pausarlo en borrador (sin perder datos), o «Archivarlo» para quitarlo de tu catálogo público y liberar su lugar en la cuota de catálogos de tu plan.'
      },
      {
        question: '¿Cómo comparto mi catálogo?',
        answer: 'Una vez publicado, copia el enlace público desde «Compartir enlace» o comparte el código QR por WhatsApp, redes sociales o impreso en tu local.'
      },
      {
        question: '¿Cómo genero o utilizo mi QR?',
        answer: 'Al publicar tu catálogo se genera automáticamente su código QR. Pulsa «Ver QR» para descargarlo; cualquier cliente puede escanearlo con la cámara de su celular sin instalar ninguna app.'
      },
      {
        question: '¿Puedo modificar mi catálogo después de publicarlo?',
        answer: 'Sí. Puedes editar productos, precios, fotos, categorías o diseño en cualquier momento y los cambios se reflejan al instante en el mismo enlace y código QR.'
      }
    ]
  },
  {
    id: 'productos-y-categorias',
    order: '03',
    moduleLabel: 'Productos y categorías',
    title: 'Maestro de Productos, Materia prima, categorías, SKU e imágenes',
    summary: 'Cómo administrar tus Productos terminados reutilizables, Materia prima interna, categorías obligatorias, imágenes y reglas de nombre único.',
    planBadge: 'Todos los planes',
    visibility: 'public',
    audience: 'module',
    requiredModule: 'CATALOGS',
    route: '/app/products',
    routeLabel: 'Ir a Productos',
    relatedIds: ['catalogos-y-productos', 'inventario'],
    keywords: [
      'producto', 'productos', 'producto terminado', 'materia prima', 'insumo', 'maestro', 'platillo', 'articulo',
      'insertar', 'agregar producto', 'agregar existente', 'vincular', 'editar producto', 'renombrar', 'duplicado',
      'mismo nombre', 'eliminar producto', 'borrar producto', 'quitar producto', 'archivar producto', 'ocultar producto',
      'categoria', 'categorias', 'todo', 'sin categoria', 'eliminar categoria', 'organizar',
      'precio', 'precios', 'precio maestro', 'precio propio', 'precio habitual', 'precio regular', 'precio tachado', 'oferta', 'descuento', 'sincronizar precio', 'sku',
      'autocompletado', 'buscar producto', 'buscar categoria', 'paginacion', 'tabla de productos',
      'imagen', 'imagenes', 'foto', 'fotos', 'principal', 'borrar imagen', 'eliminar foto', 'ingredientes',
      'descripcion', 'solo lectura', 'limite', 'sin control de stock'
    ],
    rules: [
      'Solo los Productos terminados (Menú → Productos → Producto terminado) se pueden agregar o vincular a catálogos; la Materia prima es exclusivamente de control interno y tiene su propia cuota independiente.',
      'Nombre único por negocio: no se permiten dos productos activos con el mismo nombre (sin importar categoría, catálogo o SKU). Para vender el mismo producto en varios catálogos usa «+ Agregar existente» con categoría y precio propios.',
      'Categoría obligatoria en catálogos: al crear, editar o vincular un producto en un catálogo debes asignarle una categoría activa de ese catálogo. En el catálogo público, la pestaña «Todo» sigue existiendo como filtro general.',
      'Al menos 1 imagen obligatoria (hasta 3 · JPEG, PNG o WebP · máx. 5 MB): no se puede guardar ni vincular un producto sin fotos ni eliminar su última imagen. Todos los cambios de fotos (agregar, quitar o cambiar la principal) quedan en borrador y solo se guardan al pulsar «Guardar producto».',
      'Renombrar un producto maestro actualiza su nombre en todos los catálogos donde esté vinculado, pero conserva intacto el nombre histórico en pedidos, tickets y cortes ya realizados.',
      'Precios por catálogo y precio habitual (tachado): el checkbox «Mostrar como oferta (precio de comparación en este catálogo)» y el «Precio habitual» se configuran exclusivamente dentro de cada catálogo (nunca en el maestro global) y exigen que el precio habitual sea mayor al precio de venta, mostrando ahorro y badge -X% en la carta pública.',
      'Sincronización de precios desde Menú → Productos: la tabla indica por fila si cada catálogo usa «Precio maestro» o «Precio propio». Al editar un producto terminado, el check «Aplicar este precio de venta a todos los catálogos vinculados al guardar» inicia desmarcado por defecto y conserva por producto la última preferencia guardada.',
      'No existe borrado físico de productos para proteger tu historial; al pulsar «Archivar» el producto sale de los catálogos activos y libera su lugar en el cupo de tu plan.'
    ],
    steps: [
      {
        heading: 'Cómo crear categorías en un catálogo',
        items: [
          'Ve a «Menú → Catálogos» y abre el catálogo que deseas administrar.',
          'En la sección «Categoría», escribe el nombre (ej. Tacos, Bebidas, Postres) y pulsa «Añadir categoría». Necesitas al menos una categoría activa antes de agregar productos.'
        ]
      },
      {
        heading: 'Cómo crear o reutilizar un producto terminado',
        items: [
          'Desde «Menú → Productos → Producto terminado» pulsa «+ Nuevo producto terminado», captura Nombre único, Precio base, SKU (autogenerado o manual), Descripción, Ingredientes y al menos 1 imagen, y pulsa «Guardar producto».',
          'Para llevar un producto existente a uno o varios catálogos sin duplicarlo, abre el catálogo en «Menú → Catálogos», pulsa «+ Agregar existente», escribe el nombre o SKU en el selector con autocompletado, define su precio para ese catálogo y selecciona su Categoría obligatoria (también con búsqueda).'
        ]
      },
      {
        heading: 'Cómo editar productos y administrar imágenes sin autoguardado',
        items: [
          'Pulsa «Editar» en «Menú → Productos» o en la tabla del catálogo dentro de «Menú → Catálogos» (la vista se desplaza automáticamente al inicio del formulario; tanto la tabla del catálogo como «Producto terminado» cuentan con buscador y paginación de 10 por página).',
          'Puedes agregar nuevas fotos (hasta 3), elegir cuál será la principal con el radio button «Establecer como principal» (incluso en fotos recién cargadas) o marcar una foto para quitar con la «×» (conservando al menos 1).',
          'Ningún cambio en imágenes se guarda en automático: se aplican todos juntos al pulsar «Guardar producto», o se descartan por completo si pulsas «Cancelar».'
        ]
      },
      {
        heading: 'Cómo eliminar (archivar) un producto del catálogo',
        items: [
          'Ve a «Menú → Productos» o al editor del catálogo y pulsa «Archivar» y confirma.',
          'Si el producto estaba en varios catálogos y lo archivas desde un catálogo específico, solo se desvincula de ese catálogo; desde «Menú → Productos» se archiva en todo el negocio y libera su cupo.'
        ]
      }
    ],
    faqs: [
      {
        question: '¿Puedo tener dos productos con el mismo nombre en distintas categorías o catálogos?',
        answer: 'No. El sistema no permite dos productos activos con el mismo nombre dentro del negocio (aunque cambies mayúsculas, acentos, categoría o SKU). Si es el mismo producto para otro catálogo, vincúlalo con «+ Agregar existente»; si es otra presentación, dale un nombre diferenciador.'
      },
      {
        question: '¿Los productos de Materia prima se pueden agregar a los catálogos?',
        answer: 'No. Solo los Productos terminados se publican en los catálogos. La Materia prima es únicamente de control interno de insumos y existencias en «Menú → Productos → Materia prima» y «Menú → Inventario → Materia prima».'
      },
      {
        question: '¿Sigue existiendo la pestaña «Todo» en el catálogo público si la categoría es obligatoria?',
        answer: 'Sí. «Todo» no es una categoría guardada en base de datos, sino el filtro inicial del catálogo público para que tus clientes vean todos los productos juntos además de filtrar por cada categoría.'
      },
      {
        question: '¿Por qué no puedo guardar un producto sin imagen o borrar su última foto?',
        answer: 'Cada producto terminado debe tener al menos 1 imagen (y hasta 3). Si deseas cambiar la única foto de un producto, agrega primero la nueva imagen dentro de «Editar», quita la anterior con la «×» y pulsa «Guardar producto».'
      },
      {
        question: '¿Si cambio el nombre de un producto en Productos, se modifica en los catálogos o en pedidos pasados?',
        answer: 'El nuevo nombre se actualiza automáticamente en todos los catálogos donde esté vinculado ese producto maestro, pero todos los pedidos, tickets y cortes anteriores conservan intacto el nombre histórico que tenía el producto al momento de la compra.'
      },
      {
        question: '¿Si cambio el precio en Menú → Productos, se modifica en todos mis catálogos?',
        answer: 'Depende del check «Aplicar este precio de venta a todos los catálogos vinculados al guardar» (inicia desmarcado por defecto y conserva tu última preferencia por producto). Si lo marcas al guardar, todos los catálogos vinculados adoptan el nuevo precio reemplazando precios propios previos; si lo dejas desmarcado, solo cambian los que usan «Precio maestro» y los de «Precio propio» solo se editan entrando directo a su catálogo.'
      },
      {
        question: '¿Cómo muestro un precio tachado o de oferta en un producto?',
        answer: 'Entra a «Menú → Catálogos → selecciona tu catálogo», edita o vincula el producto, activa «Mostrar como oferta (precio de comparación en este catálogo)» e ingresa un «Precio habitual» mayor al «Precio de venta». El editor muestra la vista previa de ahorro y la carta pública despliega el precio final, el precio habitual tachado y el porcentaje -X%.'
      },
      {
        question: '¿Cómo encuentro rápido un producto o categoría cuando tengo muchos en mi catálogo?',
        answer: 'Tanto la tabla de «Menú → Productos → Producto terminado» como la nueva tabla de productos dentro del editor de cada catálogo incluyen buscador (nombre, SKU o descripción), filtro por categoría y paginación de 10 elementos por página. Además, los selectores de «Producto terminado» y «Categoría» permiten escribir para autocompletar opciones.'
      },
      {
        question: '¿Cómo elimino un producto?',
        answer: 'Por seguridad e integridad de tus pedidos, tickets e inventario, los productos no se borran físicamente. Al pulsar «Archivar» desaparece del catálogo público, pasa a estado Archivado y libera su lugar en el límite de productos activos.'
      },
      {
        question: '¿Por qué un producto aparece en modo solo lectura?',
        answer: 'Ocurre si el negocio regresó al plan Gratis y supera el límite de productos de ese plan. No se borra ningún dato y al renovar se desbloquea la edición.'
      }
    ]
  },
  {
    id: 'pedidos-y-catalogo-publico',
    order: '04',
    moduleLabel: 'Pedidos',
    title: 'Pedidos, entregas a domicilio con mapa, estados y envío a Caja',
    summary: 'Cómo reciben tus clientes el carrito desde el catálogo QR, seguimiento de estados, comandas para cocina y envío a Caja.',
    planBadge: 'Estándar · Profesional · Premium',
    visibility: 'public',
    audience: 'module',
    requiredModule: 'ORDERS',
    route: '/app/orders',
    routeLabel: 'Ir a Pedidos',
    relatedIds: ['catalogos-y-productos', 'caja-y-tickets', 'inventario'],
    keywords: [
      'pedido', 'pedidos', 'orden', 'ordenes', 'comanda', 'cocina', 'estado', 'status', 'pendiente',
      'aceptar', 'preparacion', 'listo', 'entregado', 'cancelar', 'rechazar', 'domicilio', 'envio',
      'costo de envio', 'tarifa', 'tarifas', 'kilometro', 'km', 'distancia', 'mapa', 'ubicacion',
      'direccion', 'recoleccion', 'mesa', 'whatsapp', 'iva', 'restar', 'quitar', 'nota',
      'subtotal', 'ticket', 'caja', 'enviar a caja'
    ],
    rules: [
      'Los pedidos del catálogo público se guardan primero en estado Pendiente de confirmación antes de abrir WhatsApp; no dependen de que el cliente envíe el mensaje.',
      'En el catálogo público cada tarjeta muestra controles «− cantidad +» y botón de nota «📝» sin deformar la cuadrícula.',
      'El modal de confirmación desglosa Subtotal (base sin IVA), IVA (16 % incluido) y Total.',
      'En Entrega a domicilio la dirección siempre es obligatoria y el cliente no captura manualmente el envío: según lo configurado por el propietario en Datos del negocio → Configurar tarifas, puede ser sin costo, tarifa base fija o cálculo automático por distancia (Tarifa base + km aprox. × Tarifa/km, exigiendo ubicación en el mapa).',
      'Flujo de estados: Pendiente → Aceptado → En preparación → Listo → Entregado (o Rechazado/Cancelado).',
      'Todos los métodos de entrega (Entrega a domicilio, Recoger en el negocio y Consumo en el local) permiten cobro anticipado en Caja desde Pendiente de confirmación hasta Entregado (excepto Rechazado y Cancelado), permaneciendo abiertos hasta marcarse como Entregado y descontando inventario físico únicamente al entregarse.',
      'Un pedido ya cobrado (Pagado) en Pendiente de confirmación no puede rechazarse; solo puede cancelarse.'
    ],
    steps: [
      {
        heading: 'Cómo recibir y consultar pedidos',
        items: [
          'Cuando el cliente confirma su carrito desde tu catálogo QR, el pedido aparece automáticamente en «Menú → Pedidos».',
          'Filtra por estado, tipo de entrega (Mesa, Recolección, Domicilio) o fecha y abre el pedido para ver detalle y notas.'
        ]
      },
      {
        heading: 'Cómo actualizar estados e imprimir comanda',
        items: [
          'Revisa los artículos (haz clic en las miniaturas para ver la galería ampliada), notas por producto y notas generales.',
          'Imprime la Comanda para cocina y avanza los estados: Aceptar pedido → Comenzar preparación → Marcar como listo → Marcar entregado.'
        ]
      },
      {
        heading: 'Cómo enviar un pedido a Caja',
        items: [
          'En cualquier pedido activo (desde Pendiente de confirmación hasta Entregado, en cualquiera de las 3 modalidades), pulsa «Cobrar / Ticket en Caja».',
          'El sistema abrirá «Menú → Caja» en la pestaña correspondiente (Por cobrar o Cobrados) con el pedido preseleccionado.'
        ]
      },
      {
        heading: 'Cómo rechazar o cancelar un pedido',
        items: [
          'Si el pedido está en «Pendiente de confirmación» y no podrás surtirlo, pulsa «Rechazar» e indica un motivo opcional.',
          'Si el pedido ya fue aceptado, pulsa «Cancelar». Con el control de stock activo, cancelar antes de entregar devuelve las existencias automáticamente; cancelar después de entregar conserva el saldo y genera un aviso interno para capturar una entrada manual.'
        ]
      }
    ],
    faqs: [
      {
        question: '¿Cómo funciona el sistema de pedidos?',
        answer: 'Tus clientes eligen productos desde tu catálogo QR, seleccionan consumo en mesa, recolección o entrega a domicilio (con mapa interactivo) y confirman. El pedido se guarda de inmediato en tu panel antes de abrir WhatsApp con el resumen prellenado.'
      },
      {
        question: '¿Dónde puedo consultar los pedidos de mis clientes?',
        answer: 'En «Menú → Pedidos» puedes ver todos los pedidos entrantes, filtrarlos por estado, tipo de entrega o fecha, imprimir comandas y cambiar su estado.'
      },
      {
        question: '¿Cómo funciona el envío de pedidos a caja?',
        answer: 'Si tu plan incluye el módulo Caja (Profesional o Premium), desde «Menú → Pedidos» puedes pulsar «Cobrar / Ticket en Caja» en cualquier estado desde Pendiente de confirmación hasta Entregado (para las 3 modalidades). Si aún no está Entregado, el pedido permanecerá abierto y su inventario físico se descontará hasta que se marque como Entregado.'
      },
      {
        question: '¿Cómo se calcula el costo de entrega a domicilio?',
        answer: 'El cliente no escribe el costo de envío manualmente. Según lo que el propietario configure en «Menú → Datos del negocio → 🛵 Configurar tarifas», el pedido puede no incluir envío, cobrar una tarifa base fija o calcular automáticamente «Tarifa base + km aprox. × Tarifa/km» al ubicar la dirección en el mapa.'
      },
      {
        question: '¿Cómo resto o quito un producto del carrito desde el catálogo?',
        answer: 'En cuanto agregas un producto aparece un selector «− cantidad +» directamente sobre su tarjeta (y también dentro del carrito) para sumar, restar o eliminarlo del pedido, además del botón «📝» para agregar una nota.'
      },
      {
        question: '¿Por qué puede aparecer un aviso de que no se pudo actualizar un pedido?',
        answer: 'Aparece cuando el control de stock está activo y algún producto del pedido no tiene registro en «Menú → Inventario» o no cuenta con existencias disponibles al aceptarlo, cuando otro usuario ya modificó el estado del pedido, o si intentas rechazar un pedido ya cobrado (solo puede cancelarse).'
      },
      {
        question: '¿Cuáles son los estados de un pedido?',
        answer: 'Pendiente de confirmación, Aceptado, En preparación, Listo, Entregado, Rechazado y Cancelado.'
      }
    ]
  },
  {
    id: 'planes-pagos-y-gracia',
    order: '05',
    moduleLabel: 'Suscripción y pagos',
    title: 'Planes, precios, Mercado Pago, transferencias y periodo de gracia',
    summary: 'Qué incluye cada plan, cómo contratar o cambiar de plan, métodos de pago disponibles y reglas de vigencia y gracia.',
    planBadge: 'Público / Propietario',
    visibility: 'public',
    audience: 'public_and_owner',
    route: '/app/subscription',
    routeLabel: 'Ir a Suscripción y pagos',
    relatedIds: ['cuenta-y-acceso', 'datos-del-negocio-y-expansiones'],
    keywords: [
      'plan', 'planes', 'precio', 'precios', 'suscripcion', 'contratar', 'cambiar plan', 'cancelar',
      'pago', 'pagos', 'metodos de pago', 'historial de pagos', 'mercado pago', 'tarjeta', 'oxxo',
      'transferencia', 'referencia', 'dolares', 'usd', 'mxn', 'tipo de cambio', 'vencimiento',
      'gracia', 'extension', 'gratis', 'estandar', 'profesional', 'premium', 'renovar'
    ],
    rules: [
      'Planes vigentes: Gratis ($0), Estándar ($10 USD/mes), Profesional ($15 USD/mes) y Premium ($25 USD/mes), IVA incluido, pagaderos en MXN al tipo de cambio de referencia vigente.',
      'Métodos de pago disponibles: Mercado Pago (tarjeta de crédito/débito y pago en OXXO con acreditación automática) o transferencia bancaria manual (requiere validación administrativa).',
      'Al vencer un plan pagado tienes 5 días de gracia base; si envías una referencia de pago durante el día 4 o 5, obtienes una única extensión de 3 días adicionales.',
      'Si vence la gracia sin pago aprobado, tu cuenta regresa al plan Gratis sin borrar cuentas, productos ni historial.'
    ],
    steps: [
      {
        heading: 'Cómo contratar, mejorar o renovar un plan',
        items: [
          'Inicia sesión como propietario y ve a «Menú → Suscripción y pagos».',
          'Selecciona el plan deseado y marca los módulos incluidos que quieres activar.',
          'Elige Mercado Pago (tarjeta u OXXO) o Transferencia bancaria manual y completa el proceso. Consulta tus comprobantes en «Menú → Historial de pagos».'
        ]
      }
    ],
    faqs: [
      {
        question: '¿Qué incluye el plan gratuito?',
        answer: 'El plan Gratis ($0) incluye 1 catálogo digital, 1 categoría, hasta 5 productos, código QR descargable y personalización digital completa (colores, tipografía, logotipo, temas y fondos) sin fecha de vencimiento.'
      },
      {
        question: '¿Qué diferencia existe entre los planes?',
        answer: 'Estándar amplía catálogos/productos, incluye PDF y el módulo de Pedidos. Profesional agrega Inventario, Caja (hasta 2 cajas), Dashboard BI y equipo de hasta 5 usuarios. Premium ofrece catálogos, categorías y productos ilimitados, hasta 10 usuarios y hasta 10 cajas.'
      },
      {
        question: '¿Cómo contrato un plan?',
        answer: 'Crea tu cuenta gratis, ingresa a «Menú → Suscripción y pagos», selecciona el plan y los módulos que necesitas, y realiza el pago por Mercado Pago o transferencia bancaria.'
      },
      {
        question: '¿Qué métodos de pago están disponibles?',
        answer: 'Tarjeta de crédito/débito y ficha OXXO mediante Mercado Pago (activación automática), o transferencia bancaria manual registrando tu referencia para validación administrativa.'
      },
      {
        question: '¿Cómo cancelo o modifico mi suscripción?',
        answer: 'Puedes cambiar a un plan superior (upgrade inmediato) o inferior (aplica al terminar tu periodo vigente) desde «Menú → Suscripción y pagos». No hay cargos automáticos forzosos: si decides no renovar al finalizar tu periodo y gracia, tu cuenta regresa automáticamente al plan Gratis conservando tus datos.'
      },
      {
        question: '¿Dónde consulto mis pagos anteriores?',
        answer: 'Como propietario, ve a «Menú → Historial de pagos» para ver todos tus pagos, método, tipo de cambio y estado.'
      }
    ]
  },
  {
    id: 'inventario',
    order: '06',
    moduleLabel: 'Inventario',
    title: 'Control de existencias, entradas, salidas y stock bajo',
    summary: 'Administra existencias por producto, activa el descuento automático con pedidos y revisa el historial de movimientos.',
    planBadge: 'Profesional · Premium',
    visibility: 'authenticated',
    audience: 'module',
    requiredModule: 'INVENTORY',
    route: '/app/inventory',
    routeLabel: 'Ir a Inventario',
    relatedIds: ['productos-y-categorias', 'pedidos-y-catalogo-publico'],
    keywords: [
      'inventario', 'stock', 'existencias', 'fisico', 'reservado', 'disponible', 'materia prima', 'insumos',
      'entrada', 'salida', 'ajuste', 'merma', 'produccion', 'movimientos', 'kardex',
      'minimo', 'bajo minimo', 'alerta', 'descontar', 'devolver', 'archivado', 'almacen'
    ],
    rules: [
      'Inventario se divide en 2 pestañas independientes: Producto terminado (con columnas Físico, Reservado y Disponible) y Materia prima (insumos con cuota independiente igual al límite de productos de tu plan).',
      'El control automático de stock con pedidos comienza desactivado por defecto y está desacoplado del cobro: aceptar un pedido reserva stock (baja Disponible); cobrar anticipadamente en Caja mantiene el stock en Reservado; marcar como Entregado realiza la salida física definitiva.',
      'Si se cancela antes de entregar se libera la reserva automáticamente; si se cancela después de entregar conserva el saldo y avisa para registrar entrada manual.',
      'Las existencias físicas, reservadas y niveles mínimos nunca pueden ser negativos.'
    ],
    steps: [
      {
        heading: 'Cómo agregar un producto terminado o materia prima al inventario',
        items: [
          'Para Producto terminado: ve a «Menú → Inventario → Producto terminado» y pulsa «+ Agregar producto» (selecciona el producto maestro, existencia inicial, unidad y stock mínimo).',
          'Para Materia prima: registra tus insumos en «Menú → Productos → Materia prima» y controla compras, salidas a cocina/producción, mermas y ajustes en «Menú → Inventario → Materia prima».'
        ]
      },
      {
        heading: 'Cómo registrar entradas, salidas o ajustes',
        items: [
          'En «Menú → Inventario», elige la pestaña Producto terminado o Materia prima y selecciona el artículo en la tabla.',
          'En la sección «Movimientos» elige el tipo, captura la cantidad y una nota opcional, y pulsa «Registrar movimiento».'
        ]
      }
    ],
    faqs: [
      {
        question: '¿Por qué un producto nuevo aparece como «Sin control de stock»?',
        answer: 'Porque crear un producto terminado en «Menú → Productos» o en un catálogo no le asigna existencias automáticamente. Para controlar su stock, ve a «Menú → Inventario → Producto terminado → + Agregar producto», selecciónalo (aparece con su nombre y SKU aunque aún no esté en un catálogo) y captura su existencia inicial y unidad.'
      },
      {
        question: '¿Por qué un pedido ya cobrado sigue en Inventario Reservado?',
        answer: 'Porque el cobro anticipado está desacoplado de la salida física. El stock se reserva al aceptar el pedido y se descuenta definitivamente de tu inventario Físico cuando marcas el pedido como Entregado.'
      },
      {
        question: '¿Por qué no me deja aceptar un pedido si tengo el control de stock activo?',
        answer: 'Porque alguno de los productos del pedido no está dado de alta en Inventario o no tiene existencias Disponibles (Físico − Reservado) suficientes para cubrir la cantidad solicitada.'
      }
    ]
  },
  {
    id: 'caja-y-tickets',
    order: '07',
    moduleLabel: 'Caja',
    title: 'Cobros en Caja, múltiples cajas físicas, cortes Z y entrega de turno',
    summary: 'Registra pagos, administra múltiples cajas según tu plan (Profesional máx. 2, Premium máx. 10), genera cortes independientes y abre nuevas sesiones.',
    planBadge: 'Profesional (2 cajas) · Premium (10 cajas)',
    visibility: 'authenticated',
    audience: 'module',
    requiredModule: 'CASHIER',
    route: '/app/cashier',
    routeLabel: 'Ir a Caja',
    relatedIds: ['pedidos-y-catalogo-publico', 'dashboard-bi'],
    keywords: [
      'caja', 'cajas', 'cobrar', 'cobro', 'pago', 'efectivo', 'tarjeta', 'terminal', 'transferencia', 'cambio',
      'ticket', 'imprimir', 'corte', 'corte z', 'corte del dia', 'arqueo', 'gaveta', 'fondo inicial', 'cobrados',
      'por cobrar', 'mesa', 'listo', 'entregado', 'nueva sesion', 'reaperturar', 'reapertura', 'entrega de responsabilidad',
      'relevo', 'turno', 'limite de cajas', 'administrar cajas', 'barra', 'terraza',
      'entrada de efectivo', 'retiro de efectivo', 'movimientos', 'arqueo ciego', 'gasto', 'proveedor'
    ],
    rules: [
      'Límite de cajas físicas activas: Plan Profesional permite máximo 2 cajas y Plan Premium permite máximo 10 cajas (inicia con Caja Principal).',
      'Al generar un corte de caja (Corte Z), la caja queda cerrada e inmutable y bloquea nuevos cobros hasta pulsar «Abrir nueva sesión de caja».',
      'Cada nueva sesión queda vinculada al corte anterior, genera su propio corte independiente y el consolidado del día suma todos los cortes sin duplicar ventas ni pagos.',
      'Si otro cajero tiene una sesión activa en la misma caja física, el cajero entrante usa «Continuar sesión (entrega de turno)» con arqueo rápido de efectivo (esperado vs. contado al recibir) para deslindar responsabilidades.',
      'Las tres modalidades (Entrega a domicilio, Recoger en el negocio y Consumo en el local) permiten cobro anticipado desde Pendiente de confirmación hasta Entregado (excepto Rechazado y Cancelado); el inventario físico se descuenta hasta marcarse como Entregado y un pedido ya cobrado solo puede cancelarse (no rechazarse).',
      'Entradas y retiros de efectivo en sesión abierta (+ Entrada / − Retiro) actualizan el efectivo esperado de gaveta (Fondo + Cobros en efectivo + Entradas − Retiros) sin alterar ventas ni IVA; los retiros validan saldo disponible.',
      'El cierre de corte (Corte Z) opera con arqueo ciego: primero se captura el efectivo contado físicamente y al confirmar se revela el desglose completo y la diferencia.'
    ],
    steps: [
      {
        heading: 'Cómo crear o administrar cajas físicas (Propietario)',
        items: [
          'Ve a «Menú → Caja» y revisa el recuadro superior con tus cajas activas y disponibles según tu plan.',
          'Pulsa «⚙ Administrar cajas» para crear cajas con nombre propio (ej. Barra, Terraza), renombrarlas o activarlas/desactivarlas.'
        ]
      },
      {
        heading: 'Cómo registrar un cobro e imprimir el ticket',
        items: [
          'Ve a «Menú → Caja» o entra directo desde «Cobrar / Ticket en Caja» dentro de «Menú → Pedidos».',
          'Selecciona tu caja física en la barra superior, elige el pedido en «Por cobrar», selecciona el método de pago y pulsa «Registrar cobro».',
          'Pulsa «Imprimir ticket» para emitir el comprobante.'
        ]
      },
      {
        heading: 'Cómo generar un corte de caja y abrir una nueva sesión después',
        items: [
          'En «Menú → Caja», pulsa «Generar corte de caja», captura el efectivo contado físicamente y confirma para cerrar la sesión.',
          'Si llega un nuevo pedido después del cierre, pulsa «Abrir nueva sesión de caja», revisa los cortes previos del día, ingresa el fondo inicial y confirma.'
        ]
      },
      {
        heading: 'Cómo entregar turno (relevo de caja) o desactivar una caja',
        items: [
          'Si otro cajero dejó una sesión abierta en la misma caja física, pulsa «Continuar sesión (entrega de turno)», captura el efectivo contado físicamente (arqueo rápido) y confirma para registrar la diferencia y el nuevo responsable.',
          'Para desactivar una caja física secundaria sin perder su historial de cortes, entra a «⚙ Administrar cajas» y cámbiala a inactiva; así liberas un lugar en la cuota de cajas de tu plan.'
        ]
      }
    ],
    faqs: [
      {
        question: '¿Cuántas cajas físicas puedo crear según mi plan?',
        answer: 'El plan Profesional permite hasta 2 cajas físicas activas y el plan Premium permite hasta 10 cajas físicas activas. Puedes ver cuántas te quedan en el recuadro superior de Menú → Caja.'
      },
      {
        question: '¿Si abro una nueva sesión y genero otro corte el mismo día se duplican las ventas?',
        answer: 'No. Cada corte es independiente y agrupa solo los cobros de su sesión; el consolidado del día suma todos los cortes sin duplicar ventas ni pagos.'
      },
      {
        question: '¿Cómo registro entradas o retiros de efectivo en Caja y cómo funciona el arqueo ciego?',
        answer: 'Con la sesión abierta pulsa «+ Entrada» o «− Retiro», captura el monto y motivo (los retiros validan saldo en gaveta y no afectan ventas). Al cerrar el corte se aplica arqueo ciego: primero ingresas el efectivo contado y al confirmar se revela el desglose completo (fondo, cobros en efectivo, entradas, retiros, esperado y diferencia) junto con el botón para imprimir el Corte Z.'
      },
      {
        question: '¿Puedo cobrar un pedido antes de marcarlo como Entregado?',
        answer: 'Sí. En las tres modalidades puedes registrar el cobro anticipado desde Pendiente de confirmación hasta Entregado (excepto pedidos rechazados o cancelados). El pedido permanecerá abierto y el artículo se descontará del inventario físico hasta que sea marcado como Entregado.'
      }
    ]
  },
  {
    id: 'dashboard-bi',
    order: '08',
    moduleLabel: 'Dashboard BI',
    title: 'Métricas ejecutivas, ventas, productos estrella e insights',
    summary: 'Interpreta los KPIs del negocio por periodo, ingresos cobrados vs. pendientes, horas pico y alertas operativas.',
    planBadge: 'Profesional · Premium',
    visibility: 'authenticated',
    audience: 'module',
    requiredModule: 'DASHBOARD',
    route: '/app/dashboard',
    routeLabel: 'Ir a Dashboard BI',
    relatedIds: ['caja-y-tickets', 'pedidos-y-catalogo-publico'],
    keywords: [
      'dashboard', 'bi', 'metricas', 'estadisticas', 'reportes', 'ventas', 'ingresos', 'ticket promedio',
      'productos estrella', 'top', 'horas pico', 'clientes recurrentes', 'entregados sin cobrar',
      'insights', 'graficas', 'resumen ejecutivo'
    ],
    rules: [
      'Disponible en planes Profesional y Premium para usuarios cuyo rol tenga habilitado el permiso Dashboard BI.',
      'Compara automáticamente el periodo seleccionado (Hoy, 7 días, 30 días o 90 días) contra el periodo inmediato anterior.',
      'El indicador «Entregados sin cobrar» cuenta pedidos en estado Entregado cuyo cobro aún no se registra en Caja.'
    ],
    steps: [
      {
        heading: 'Cómo consultar el rendimiento del negocio',
        items: [
          'Ve a «Menú → Dashboard BI» y elige el rango de fechas superior (Hoy, 7 días, 30 días o 90 días).',
          'Revisa KPIs principales, tendencia diaria, top 5 productos, canales de entrega, métodos de pago y alertas de stock bajo.'
        ]
      }
    ],
    faqs: [
      {
        question: '¿Por qué aparece un pedido entregado sin cobrar en el Dashboard?',
        answer: 'Porque en Pedidos ya se marcó como Entregado, pero todavía no se registra su pago en el módulo de Caja.'
      },
      {
        question: '¿Qué pedidos se consideran en ingresos, Top clientes y Consumo promedio?',
        answer: 'Los ingresos cobrados, ventas diarias, productos estrella y canales consideran únicamente pedidos cobrados en Caja (Paid) vinculados a clientes en el directorio. Las métricas de Top clientes, clientes nuevos/recurrentes y consumo promedio excluyen además a «Público en General». Los pedidos no entregados, cancelados y rechazados se muestran en su propio desglose por estatus.'
      }
    ]
  },
  {
    id: 'equipo-y-roles',
    order: '09',
    moduleLabel: 'Equipo y roles',
    title: 'Invitaciones, roles por módulo y transferencia de propiedad',
    summary: 'Invita colaboradores, define permisos por módulo (cocina, caja, almacén), desactiva cuentas o transfiere la administración.',
    planBadge: 'Propietario · Prof. (5) · Prem. (10)',
    visibility: 'authenticated',
    audience: 'owner',
    route: '/app/team',
    routeLabel: 'Ir a Equipo y roles',
    relatedIds: ['cuenta-y-acceso', 'datos-del-negocio-y-expansiones'],
    keywords: [
      'equipo', 'usuarios', 'usuario', 'miembros', 'miembro', 'empleado', 'colaborador', 'personal',
      'invitar', 'invitacion', 'cancelar invitacion', 'revocar invitacion', 'enlace', 'rol', 'roles',
      'eliminar rol', 'cambiar rol', 'permisos', 'cajero', 'cocinero', 'mesero', 'almacen',
      'desactivar', 'deshabilitar', 'inactivar', 'bloquear usuario', 'dar de baja', 'eliminar usuario',
      'borrar usuario', 'reactivar', 'habilitar usuario', 'transferir', 'propietario', 'administrador',
      'owner', 'asientos'
    ],
    rules: [
      'Exclusivo del propietario (Administrador / OWNER).',
      'Los usuarios no se eliminan físicamente para conservar la auditoría de pedidos, cobros, cortes e inventario; al deshabilitarlos (estado Inactivo) pierden inmediatamente el acceso a iniciar sesión y al panel, y liberan su asiento.',
      'El cupo de asientos suma usuarios activos + invitaciones pendientes (Profesional: 5, Premium: 10, Gratis/Estándar: 1).',
      'Los roles personalizados permiten elegir exactamente qué módulos ve cada persona (Catálogos, Pedidos, Inventario, Caja, Dashboard BI). No se puede eliminar un rol que tenga usuarios o invitaciones asignadas.',
      'No se puede desactivar al propietario actual sin transferir primero la administración a otro miembro activo.'
    ],
    steps: [
      {
        heading: 'Cómo deshabilitar (desactivar) o reactivar un usuario',
        items: [
          'Ve a «Menú → Equipo y roles → Miembros» y ubica al colaborador en la tabla de miembros.',
          'En la columna de estado, desmarca la casilla «Activo» (cambiará a «Inactivo») para bloquear inmediatamente su inicio de sesión y acceso al panel, liberando el asiento de tu plan.',
          'Si más adelante vuelve a colaborar contigo, marca nuevamente la casilla «Activo» (siempre que tu plan tenga un asiento disponible).',
          'Importante: el propietario actual (Administrador) no puede desactivarse sin transferir primero la administración a otro miembro activo.'
        ]
      },
      {
        heading: 'Cómo invitar a un colaborador o cancelar una invitación',
        items: [
          'Ve a «Menú → Equipo y roles → Miembros» y pulsa «Invitar miembro».',
          'Ingresa su correo, selecciona su rol, genera el enlace de un solo uso (vigencia 7 días) y compárteselo.',
          'Si deseas anular una invitación pendiente, baja a la sección «Invitaciones pendientes» y pulsa «Cancelar invitación» para liberar el asiento.'
        ]
      },
      {
        heading: 'Cómo cambiar el rol de un miembro o transferir la administración',
        items: [
          'En «Menú → Equipo y roles → Miembros», cambia el rol directamente desde el selector desplegable de la fila del colaborador.',
          'Para transferir la propiedad del negocio, pulsa «Transferir admin» en la fila de un miembro activo y confirma el cambio.'
        ]
      },
      {
        heading: 'Cómo crear, editar o eliminar un rol personalizado',
        items: [
          'Ve a «Menú → Equipo y roles → Roles y permisos», pulsa «Crear rol» (o «Cargar roles sugeridos») y marca solo los módulos autorizados.',
          'Para borrar un rol personalizado, pulsa «Eliminar» (solo se permite si ningún miembro ni invitación pendiente lo tiene asignado; los roles de sistema Administrador y General no se pueden eliminar).'
        ]
      }
    ],
    faqs: [
      {
        question: '¿Cómo deshabilito, doy de baja o elimino a un usuario de mi negocio?',
        answer: 'Ve a «Menú → Equipo y roles → Miembros» y desmarca la casilla «Activo» del usuario. Por trazabilidad de ventas, cortes y pedidos, la cuenta no se borra físicamente: queda como «Inactivo», se bloquea su inicio de sesión de inmediato y se libera su asiento para invitar a otra persona.'
      },
      {
        question: '¿Puedo desactivar mi propia cuenta si soy el propietario (Administrador)?',
        answer: 'No directamente. Primero debes pulsar «Transferir admin» sobre otro miembro activo para que asuma la propiedad del negocio; después el nuevo propietario podrá desactivar tu cuenta si es necesario.'
      },
      {
        question: '¿Qué pasa con mi equipo si mi plan baja a Gratis?',
        answer: 'Ningún miembro existente es expulsado ni borrado; solo se bloquean nuevas invitaciones o reactivaciones mientras se supere el límite de 1 asiento.'
      }
    ]
  },
  {
    id: 'datos-del-negocio-y-expansiones',
    order: '10',
    moduleLabel: 'Configuración del Negocio',
    title: 'Configuración general, métodos de entrega, tarifas, horarios y expansiones',
    summary: 'Configura la identidad, dirección física, WhatsApp, métodos de entrega disponibles, tarifas de envío, horarios y módulos de tu plan.',
    planBadge: 'Propietario',
    visibility: 'authenticated',
    audience: 'owner',
    route: '/app/business',
    routeLabel: 'Ir a Configuración del Negocio',
    relatedIds: ['planes-pagos-y-gracia', 'equipo-y-roles'],
    keywords: [
      'negocio', 'configuracion del negocio', 'datos del negocio', 'direccion', 'calle', 'colonia', 'codigo postal', 'ciudad',
      'estado', 'whatsapp', 'facebook', 'instagram', 'twitter', 'redes sociales', 'slug', 'enlace',
      'expansiones', 'modulos', 'activar modulo', 'desactivar modulo', 'tarifa', 'tarifas',
      'metodos de entrega', 'forma de entrega', 'recoger en el negocio', 'consumo en el local',
      'envio', 'domicilio', 'kilometro', 'km', 'distancia', 'mapa', 'ubicacion', 'horarios'
    ],
    rules: [
      'Solo el propietario (OWNER) puede modificar la configuración del negocio, métodos de entrega, horarios, tarifas de entrega o encender/apagar módulos de expansión.',
      'El identificador público (slug) es inmutable para que tus códigos QR impresos sigan funcionando siempre.',
      'En «Menú → Configuración del Negocio → 📦 Métodos de entrega» puedes habilitar o deshabilitar Entrega a domicilio, Recoger en el negocio y Consumo en el local (las 3 activas por defecto; mínimo 1 obligatoria).',
      'En «Menú → Configuración del Negocio → 🛵 Configurar tarifas» puedes decidir si incluyes costo de entrega en los pedidos a domicilio y elegir entre tarifa base fija o cálculo automático por distancia (Tarifa base + km × Tarifa/km con ubicación en mapa).',
      'Apagar un módulo en Expansiones o Suscripción y pagos nunca borra datos históricos.'
    ],
    steps: [
      {
        heading: 'Cómo actualizar dirección, WhatsApp y redes sociales',
        items: [
          'Ve a «Menú → Configuración del Negocio → Información general», completa la sección «Dirección del negocio», WhatsApp en formato internacional y redes sociales.',
          'Pulsa «Guardar configuración» y confirma en el modal de notificación.'
        ]
      },
      {
        heading: 'Cómo habilitar o deshabilitar métodos de entrega',
        items: [
          'Ve a «Menú → Configuración del Negocio → 📦 Métodos de entrega» y marca o desmarca Entrega a domicilio, Recoger en el negocio y Consumo en el local (al menos 1 debe permanecer activa).',
          'Pulsa «Guardar métodos de entrega». Si hay más de 1 modalidad activa, el catálogo público pedirá al cliente elegir explícitamente cuál desea; si solo hay 1, se preseleccionará automáticamente.'
        ]
      },
      {
        heading: 'Cómo configurar tarifas de entrega a domicilio (fija o automática por km)',
        items: [
          'Ve a «Menú → Configuración del Negocio → 🛵 Configurar tarifas» y activa «Incluir costo de entrega en pedidos a domicilio».',
          'Si prefieres un monto fijo, deja desactivado el cálculo automático y captura tu «Tarifa base fija».',
          'Si prefieres cálculo por distancia, activa «Calcular automáticamente el costo de envío por distancia», define tu Tarifa base y Costo por kilómetro (MXN/km), pulsa «📍 Fijar ubicación en mapa» (puedes tomar automáticamente tu dirección de Información general o elegir otra en el mapa) y guarda.'
        ]
      },
      {
        heading: 'Cómo configurar horarios de atención y fechas especiales en el calendario',
        items: [
          'Ve a «Menú → Configuración del Negocio → 🕒 Horarios de atención».',
          'Activa la casilla «Restringir pedidos en catálogos públicos fuera de horario», configura los horarios de Lunes a Domingo (Abierto/Cerrado) y pulsa «Guardar horario semanal».',
          'En el calendario mensual autorrellenado, haz clic en cualquier fecha para asignar un horario especial o marcarla como cerrada (solo aplica a ventas en catálogos; no bloquea Caja ni cierres).'
        ]
      },
      {
        heading: 'Cómo activar o desactivar módulos (Pedidos, Inventario, Caja, Dashboard BI, Clientes)',
        items: [
          'Ve a «Menú → Suscripción y pagos», marca o desmarca los módulos incluidos en tu plan activo y pulsa «Guardar módulos». También puedes ver su estado en «Menú → Expansiones».'
        ]
      }
    ],
    faqs: [
      {
        question: '¿Puedo cambiar el enlace (slug) de mi negocio?',
        answer: 'No. El slug permanece inmutable tras el registro para proteger la vigencia de los códigos QR que ya hayas impreso.'
      },
      {
        question: '¿Cómo configuro tarifas de entrega a domicilio fija o por kilómetro?',
        answer: 'Como propietario, ve a «Menú → Configuración del Negocio → 🛵 Configurar tarifas», activa «Incluir costo de entrega en pedidos a domicilio» y elige tarifa base fija o cálculo automático por distancia (Tarifa base + km × Tarifa/km fijando la ubicación de tu negocio en el mapa).'
      },
      {
        question: '¿Puedo desactivar Entrega a domicilio, Recoger en el negocio o Consumo en el local?',
        answer: 'Sí. En «Menú → Configuración del Negocio → 📦 Métodos de entrega» puedes habilitar o deshabilitar cada modalidad (las tres inician activas por defecto y siempre debe quedar al menos una). Si desactivas Entrega a domicilio, el catálogo público ocultará la opción y los campos de dirección, mapa y costo de envío.'
      },
      {
        question: '¿Los horarios de atención bloquean los cierres de Caja o el uso del panel?',
        answer: 'No. Los horarios y excepciones del calendario solo deshabilitan los botones de agregar productos y carrito en el catálogo público fuera de horario; el panel interno y Caja continúan operando normalmente.'
      }
    ]
  },
  {
    id: 'clientes',
    order: '11',
    moduleLabel: 'Clientes',
    title: 'Directorio de clientes, límite por plan, promociones y Público en General',
    summary: 'Administra tus clientes frecuentes, correo para promociones, estado, antigüedad y registro automático al cobrar en Caja.',
    planBadge: 'Todos los planes (10 / 200 / 400 / ilimitados)',
    visibility: 'authenticated',
    audience: 'module',
    requiredModule: 'CUSTOMERS',
    route: '/app/customers',
    routeLabel: 'Ir a Clientes',
    relatedIds: ['caja-y-tickets', 'dashboard-bi', 'pedidos-y-catalogo-publico'],
    keywords: [
      'cliente', 'clientes', 'directorio', 'publico en general', 'promociones', 'correo', 'telefono',
      'antiguedad', 'inactivar cliente', 'activar cliente', 'limite de clientes', 'ventas', 'consumo'
    ],
    rules: [
      'Límites de clientes activos por plan: Gratis (10), Estándar (200), Profesional (400) y Premium (ilimitados).',
      'El cliente «Público en General» es del sistema, no consume cupo de tu plan y recibe automáticamente los cobros si alcanzas tu límite sin bloquear ventas.',
      'Cuando el módulo Clientes está activo, al registrar un cobro en Caja se guarda o actualiza automáticamente al cliente (deduplicado por teléfono) sin cambiar el flujo de quien captura el pedido.',
      'El teléfono del cliente es obligatorio (mínimo 7 dígitos) y único por negocio; opcionalmente puedes guardar correo electrónico para promociones y dirección de entrega.',
      'Por defecto tienen acceso Administrador, General y el rol sugerido «Ventas» (Catálogos, Pedidos y Clientes).'
    ],
    steps: [
      {
        heading: 'Cómo activar y usar el directorio de Clientes',
        items: [
          'El propietario habilita la expansión «Clientes» desde «Menú → Suscripción y pagos» (o revisa su estado en «Menú → Expansiones»).',
          'En «Menú → Clientes» puedes ver tu cupo vigente, buscar clientes, crear o editar registros (nombre y teléfono obligatorios, correo para promociones y dirección) e inactivar o reactivar clientes.'
        ]
      }
    ],
    faqs: [
      {
        question: '¿Cómo se guardan automáticamente los clientes?',
        answer: 'Al cobrar un pedido en «Menú → Caja» (con el módulo Clientes encendido), el sistema registra o actualiza automáticamente al cliente con los datos de la orden.'
      },
      {
        question: '¿Qué pasa si llego al máximo de clientes de mi plan?',
        answer: 'No pierdes ninguna venta: los nuevos cobros se asignan automáticamente a «Público en General». También puedes inactivar clientes antiguos para liberar espacio o subir de plan.'
      }
    ]
  }
];

export function mapAdminArticlePayload(item: HelpAdminArticlePayload): HelpArticle {
  return {
    id: item.id,
    order: item.order,
    moduleLabel: item.moduleLabel,
    title: item.title,
    summary: item.summary,
    planBadge: item.planBadge,
    visibility: 'admin',
    audience: 'admin',
    route: item.route ?? undefined,
    routeLabel: item.routeLabel ?? undefined,
    keywords: item.keywords,
    rules: item.rules,
    steps: item.steps,
    faqs: item.faqs
  };
}

export function isArticleVisibleForContext(article: HelpArticle, ctx: HelpVisibilityContext): boolean {
  if (ctx.serverAllowedIds && !ctx.serverAllowedIds.has(article.id)) {
    return false;
  }

  if (article.visibility === 'admin') {
    return ctx.isAuthenticated && ctx.isPlatformAdmin;
  }

  if (!ctx.isAuthenticated) {
    return article.visibility === 'public';
  }

  if (ctx.isPlatformAdmin || ctx.isOwner) {
    return true;
  }

  if (article.audience === 'all') return true;
  if (article.audience === 'owner' || article.audience === 'public_and_owner') return false;
  if (article.audience === 'module' && article.requiredModule) {
    return ctx.hasModule(article.requiredModule);
  }
  return false;
}

export function filterVisibleHelpArticles(articles: HelpArticle[], ctx: HelpVisibilityContext): HelpArticle[] {
  return articles.filter(article => isArticleVisibleForContext(article, ctx));
}

export function resolveContextualHelpForUrl(url: string): ContextualHelpTarget {
  const clean = (url || '/app').split('?')[0].split('#')[0].toLowerCase();

  if (clean.startsWith('/app/products')) {
    return {
      label: 'Productos',
      primaryArticleId: 'productos-y-categorias',
      secondaryArticleIds: ['catalogos-y-productos', 'inventario']
    };
  }
  if (clean.startsWith('/app/catalogs/') && clean.length > '/app/catalogs/'.length) {
    return {
      label: 'Productos y Catálogo',
      primaryArticleId: 'productos-y-categorias',
      secondaryArticleIds: ['catalogos-y-productos', 'inventario']
    };
  }
  if (clean.startsWith('/app/products')) {
    return {
      label: 'Maestro de Productos',
      primaryArticleId: 'productos-y-categorias',
      secondaryArticleIds: ['catalogos-y-productos', 'inventario']
    };
  }
  if (clean.startsWith('/app/catalogs')) {
    return {
      label: 'Catálogos',
      primaryArticleId: 'catalogos-y-productos',
      secondaryArticleIds: ['productos-y-categorias', 'pedidos-y-catalogo-publico']
    };
  }
  if (clean.startsWith('/app/orders')) {
    return {
      label: 'Pedidos',
      primaryArticleId: 'pedidos-y-catalogo-publico',
      secondaryArticleIds: ['caja-y-tickets', 'inventario']
    };
  }
  if (clean.startsWith('/app/inventory')) {
    return {
      label: 'Inventario',
      primaryArticleId: 'inventario',
      secondaryArticleIds: ['productos-y-categorias', 'pedidos-y-catalogo-publico']
    };
  }
  if (clean.startsWith('/app/customers')) {
    return {
      label: 'Clientes',
      primaryArticleId: 'clientes',
      secondaryArticleIds: ['caja-y-tickets', 'dashboard-bi']
    };
  }
  if (clean.startsWith('/app/cashier')) {
    return {
      label: 'Caja',
      primaryArticleId: 'caja-y-tickets',
      secondaryArticleIds: ['pedidos-y-catalogo-publico', 'dashboard-bi']
    };
  }
  if (clean.startsWith('/app/dashboard')) {
    return {
      label: 'Dashboard BI',
      primaryArticleId: 'dashboard-bi',
      secondaryArticleIds: ['caja-y-tickets', 'pedidos-y-catalogo-publico']
    };
  }
  if (clean.startsWith('/app/subscription') || clean.startsWith('/app/payments-history')) {
    return {
      label: 'Suscripción y pagos',
      primaryArticleId: 'planes-pagos-y-gracia',
      secondaryArticleIds: ['datos-del-negocio-y-expansiones', 'equipo-y-roles']
    };
  }
  if (clean.startsWith('/app/team')) {
    return {
      label: 'Equipo y roles',
      primaryArticleId: 'equipo-y-roles',
      secondaryArticleIds: ['cuenta-y-acceso', 'planes-pagos-y-gracia']
    };
  }
  if (clean.startsWith('/app/business') || clean.startsWith('/app/modules')) {
    return {
      label: 'Configuración del Negocio',
      primaryArticleId: 'datos-del-negocio-y-expansiones',
      secondaryArticleIds: ['planes-pagos-y-gracia', 'catalogos-y-productos']
    };
  }
  return {
    label: 'Cuenta y resumen',
    primaryArticleId: 'cuenta-y-acceso',
    secondaryArticleIds: ['catalogos-y-productos', 'productos-y-categorias']
  };
}

const STOPWORDS = new Set([
  'a', 'al', 'algo', 'ante', 'como', 'con', 'cual', 'cuales', 'cuando', 'de', 'del', 'desde',
  'donde', 'el', 'ella', 'en', 'entre', 'es', 'esa', 'ese', 'eso', 'esta', 'este', 'esto',
  'fue', 'ha', 'hacer', 'hago', 'hay', 'la', 'las', 'le', 'les', 'lo', 'los', 'me', 'mi', 'mis',
  'no', 'nos', 'o', 'para', 'pero', 'por', 'porque', 'puedo', 'que', 'quien', 'se', 'si', 'sin',
  'sobre', 'su', 'sus', 'te', 'tengo', 'tu', 'un', 'una', 'uno', 'unos', 'unas', 'y', 'ya', 'yo'
]);

const SYNONYM_GROUPS: string[][] = [
  ['deshabilitar', 'deshabilito', 'desactivar', 'desactivo', 'inactivar', 'inactivo', 'bloquear', 'suspender', 'baja', 'quitar'],
  ['reactivar', 'habilitar', 'activar', 'restaurar'],
  ['eliminar', 'elimino', 'borrar', 'borro', 'quitar', 'quito', 'archivar', 'archivo', 'ocultar', 'despublicar'],
  ['usuario', 'usuarios', 'miembro', 'miembros', 'colaborador', 'colaboradores', 'empleado', 'empleados', 'personal', 'equipo', 'staff'],
  ['producto', 'productos', 'platillo', 'platillos', 'articulo', 'articulos', 'item', 'items', 'comida'],
  ['catalogo', 'catalogos', 'menu', 'menus', 'carta'],
  ['categoria', 'categorias', 'seccion', 'secciones', 'clasificacion'],
  ['contrasena', 'clave', 'password', 'pass', 'acceso', 'recuperar', 'olvide', 'restablecer'],
  ['iniciar', 'login', 'loguear', 'loguearse', 'entrar', 'ingresar', 'sesion'],
  ['imagen', 'imagenes', 'foto', 'fotos', 'fotografia', 'miniatura'],
  ['pedido', 'pedidos', 'orden', 'ordenes', 'comanda', 'comandas'],
  ['domicilio', 'envio', 'reparto', 'delivery', 'direccion', 'mapa', 'ubicacion', 'gps'],
  ['caja', 'cajas', 'cobro', 'cobros', 'cobrar', 'pago', 'pagos', 'ticket', 'recibo'],
  ['corte', 'cierre', 'arqueo', 'cuadre', 'efectivo', 'gaveta', 'relevo', 'turno'],
  ['inventario', 'stock', 'existencias', 'existencia', 'almacen', 'kardex', 'insumo'],
  ['plan', 'planes', 'precio', 'precios', 'costo', 'mensualidad', 'suscripcion', 'paquete', 'tarifa'],
  ['propietario', 'owner', 'administrador', 'admin', 'dueno', 'transferir'],
  ['rol', 'roles', 'permiso', 'permisos', 'cajero', 'cocinero', 'mesero', 'ventas'],
  ['cliente', 'clientes', 'directorio', 'comprador', 'promociones', 'antiguedad', 'publico'],
  ['horario', 'horarios', 'calendario', 'apertura', 'cierre', 'cerrado', 'abierto', 'festivo', 'atencion']
];

const SYNONYM_LOOKUP = (() => {
  const map = new Map<string, string[]>();
  for (const group of SYNONYM_GROUPS) {
    for (const term of group) {
      const existing = map.get(term) ?? [];
      for (const peer of group) {
        if (peer !== term && !existing.includes(peer)) existing.push(peer);
      }
      map.set(term, existing);
    }
  }
  return map;
})();

export function normalizeText(value: string): string {
  return value
    .toLowerCase()
    .normalize('NFD')
    .replace(/[\u0300-\u036f]/g, '')
    .replace(/[^a-z0-9\s]/g, ' ')
    .replace(/\s+/g, ' ')
    .trim();
}

function tokenize(query: string): string[] {
  const norm = normalizeText(query);
  if (!norm) return [];
  const raw = norm.split(' ').filter(t => t.length >= 2);
  const filtered = raw.filter(t => !STOPWORDS.has(t));
  return filtered.length ? filtered : raw;
}

function expandWithSynonyms(tokens: string[]): { primary: string[]; synonyms: string[] } {
  const primary = Array.from(new Set(tokens));
  const primarySet = new Set(primary);
  const synSet = new Set<string>();

  for (const token of primary) {
    const direct = SYNONYM_LOOKUP.get(token);
    if (direct) {
      for (const s of direct) {
        if (!primarySet.has(s)) synSet.add(s);
      }
      continue;
    }
    if (token.length >= 5) {
      const stem = token.slice(0, token.length - 2);
      for (const [key, peers] of SYNONYM_LOOKUP.entries()) {
        if (key.startsWith(stem) || stem.startsWith(key)) {
          if (!primarySet.has(key)) synSet.add(key);
          for (const s of peers) {
            if (!primarySet.has(s)) synSet.add(s);
          }
        }
      }
    }
  }

  return { primary, synonyms: Array.from(synSet) };
}

export function searchHelpArticles(articles: HelpArticle[], rawQuery: string): HelpSearchOutcome {
  const normalizedQuery = normalizeText(rawQuery);
  if (!normalizedQuery) {
    return { kind: 'idle', results: [] };
  }

  const rawTokens = tokenize(rawQuery);
  if (!rawTokens.length) {
    return { kind: 'idle', results: [] };
  }

  const { primary: tokens, synonyms } = expandWithSynonyms(rawTokens);
  const scored: HelpSearchResult[] = [];

  for (const article of articles) {
    const titleNorm = normalizeText(article.title);
    const moduleNorm = normalizeText(article.moduleLabel);
    const summaryNorm = normalizeText(article.summary);
    const headingsNorm = normalizeText(article.steps.map(s => s.heading).join(' '));
    const keywordsNorm = article.keywords.map(normalizeText);
    const bodyNorm = normalizeText([
      ...article.rules,
      ...article.steps.flatMap(s => [s.heading, ...s.items]),
      ...article.faqs.flatMap(f => [f.question, f.answer])
    ].join(' '));

    let score = 0;

    if (titleNorm.includes(normalizedQuery) || moduleNorm.includes(normalizedQuery)) score += 32;
    if (headingsNorm.includes(normalizedQuery)) score += 26;
    if (summaryNorm.includes(normalizedQuery)) score += 18;
    if (bodyNorm.includes(normalizedQuery)) score += 14;

    for (const token of tokens) {
      if (moduleNorm === token || keywordsNorm.includes(token)) score += 15;
      else if (keywordsNorm.some(k => k.includes(token) || (token.length >= 4 && token.includes(k)))) score += 10;

      if (titleNorm.includes(token)) score += 11;
      if (headingsNorm.includes(token)) score += 10;
      if (summaryNorm.includes(token)) score += 6;
      if (bodyNorm.includes(token)) score += 4;
      else if (token.length >= 4) {
        const stem = token.slice(0, Math.max(4, token.length - 2));
        if (titleNorm.includes(stem) || headingsNorm.includes(stem) || keywordsNorm.some(k => k.includes(stem)) || bodyNorm.includes(stem)) {
          score += 3;
        }
      }
    }

    for (const syn of synonyms) {
      if (keywordsNorm.some(k => k.includes(syn))) score += 5;
      if (headingsNorm.includes(syn) || titleNorm.includes(syn)) score += 4;
      else if (bodyNorm.includes(syn)) score += 2;
    }

    const matchedFaqs = article.faqs.filter(faq => {
      const faqNorm = normalizeText(`${faq.question} ${faq.answer}`);
      return (
        faqNorm.includes(normalizedQuery) ||
        tokens.some(t => faqNorm.includes(t)) ||
        synonyms.some(s => faqNorm.includes(s))
      );
    });

    if (matchedFaqs.length) {
      score += matchedFaqs.length * 7;
    }

    if (score > 0) {
      scored.push({ article, score, matchedFaqs });
    }
  }

  scored.sort((a, b) => b.score - a.score);

  if (!scored.length) {
    return { kind: 'none', results: [] };
  }

  const topScore = scored[0].score;
  const strongThreshold = tokens.length === 1 ? 8 : 14;
  if (topScore >= strongThreshold) {
    return {
      kind: 'exact',
      results: scored.filter(item => item.score >= Math.max(6, topScore * 0.35))
    };
  }

  return {
    kind: 'closest',
    results: scored.slice(0, 3)
  };
}

export function hydrateHelpArticlesWithPlans(articles: HelpArticle[], plans: PublicPlanSummary[]): HelpArticle[] {
  if (!plans.length) return articles;

  const fmt = (n: number) => (n < 0 ? 'ilimitados' : String(n));
  const byCode = (code: string) => plans.find(p => p.code.toUpperCase() === code);
  const free = byCode('FREE');
  const pro = byCode('PROFESSIONAL');
  const prem = byCode('PREMIUM');

  const catalogLimitsLine = `Límites vigentes por plan: ${plans
    .map(p => `${p.name} (${fmt(p.catalogLimit)} cat., ${fmt(p.categoryLimit)} categ., ${fmt(p.productLimit)} prod.)`)
    .join(', ')}.`;

  const proRegs = pro?.cashRegisterLimit ?? 2;
  const premRegs = prem?.cashRegisterLimit ?? 10;
  const cashierLimitLine = `Límite de cajas físicas activas: Plan Profesional permite máximo ${proRegs} caja(s) y Plan Premium permite máximo ${premRegs} caja(s) (inicia con Caja Principal).`;

  const proUsers = pro?.userLimit ?? 5;
  const premUsers = prem?.userLimit ?? 10;
  const seatsLine = `El cupo de asientos suma usuarios activos + invitaciones pendientes (Profesional: ${proUsers}, Premium: ${premUsers}, Gratis/Estándar: ${free?.userLimit ?? 1}).`;

  const pricingLine = `Planes vigentes: ${plans
    .map(p => (p.price <= 0 ? `${p.name} ($0)` : `${p.name} ($${p.price} ${p.currency}/mes)`))
    .join(', ')}, IVA incluido, pagaderos en MXN al tipo de cambio de referencia vigente.`;

  const freeSummaryAnswer = free
    ? `El plan ${free.name} ($0) incluye ${fmt(free.catalogLimit)} catálogo digital, ${fmt(free.categoryLimit)} categoría, hasta ${fmt(free.productLimit)} productos, código QR descargable y personalización digital completa (colores, tipografía, logotipo, temas y fondos) sin vencimiento.`
    : null;

  return articles.map(article => {
    if (article.id === 'catalogos-y-productos') {
      const rules = [...article.rules];
      if (rules.length > 0) rules[0] = catalogLimitsLine;
      return { ...article, rules };
    }
    if (article.id === 'caja-y-tickets') {
      const rules = [...article.rules];
      if (rules.length > 0) rules[0] = cashierLimitLine;
      const faqs = article.faqs.map(f =>
        f.question.includes('Cuántas cajas físicas')
          ? {
              ...f,
              answer: `El plan Profesional permite hasta ${proRegs} caja(s) física(s) activa(s) y el plan Premium permite hasta ${premRegs} caja(s) física(s) activa(s). Puedes ver cuántas te quedan en el recuadro superior de Menú → Caja.`
            }
          : f
      );
      return {
        ...article,
        planBadge: `Profesional (${proRegs} cajas) · Premium (${premRegs} cajas)`,
        rules,
        faqs
      };
    }
    if (article.id === 'equipo-y-roles') {
      const rules = [...article.rules];
      if (rules.length > 1) rules[1] = seatsLine;
      return {
        ...article,
        planBadge: `Propietario · Prof. (${proUsers}) · Prem. (${premUsers})`,
        rules
      };
    }
    if (article.id === 'planes-pagos-y-gracia') {
      const rules = [...article.rules];
      if (rules.length > 0) rules[0] = pricingLine;
      const faqs = freeSummaryAnswer
        ? article.faqs.map(f => (f.question.includes('plan gratuito') ? { ...f, answer: freeSummaryAnswer } : f))
        : article.faqs;
      return { ...article, rules, faqs };
    }
    return article;
  });
}
