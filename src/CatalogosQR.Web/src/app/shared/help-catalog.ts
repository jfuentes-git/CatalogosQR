import { PublicPlanSummary } from '../core/contracts';

export type HelpAudience = 'all' | 'public_and_owner' | 'owner' | 'module';
export type HelpModuleCode = 'CATALOGS' | 'ORDERS' | 'INVENTORY' | 'CASHIER' | 'DASHBOARD';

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
  audience: HelpAudience;
  requiredModule?: HelpModuleCode;
  route?: string;
  routeLabel?: string;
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

export const HELP_ARTICLES: HelpArticle[] = [
  {
    id: 'cuenta-y-acceso',
    order: '01',
    moduleLabel: 'Cuenta y acceso',
    title: 'Registro, inicio de sesión, perfil y contraseña',
    summary: 'Cómo crear tu cuenta, iniciar sesión, aceptar una invitación a un negocio y actualizar tu perfil o contraseña.',
    planBadge: 'Todos los planes',
    audience: 'all',
    route: '/app/profile',
    routeLabel: 'Ir a Mi perfil',
    keywords: [
      'login', 'loguearse', 'iniciar sesion', 'entrar', 'acceso', 'cuenta', 'registro', 'registrarme',
      'contrasena', 'password', 'clave', 'perfil', 'telefono', 'puesto', 'invitacion', 'aceptar',
      'desactivado', 'bloqueado', 'cerrar sesion'
    ],
    rules: [
      'Cada usuario solo puede pertenecer de forma activa a un negocio a la vez.',
      'La contraseña requiere mínimo 10 caracteres, incluyendo mayúscula, minúscula, número y un símbolo (ej. ! @ # $ .).',
      'Un usuario desactivado por el propietario no puede iniciar sesión, salvo que tenga una invitación pendiente de otro negocio.',
      'El correo electrónico en Mi perfil es de solo lectura.'
    ],
    steps: [
      {
        heading: 'Cómo iniciar sesión',
        items: [
          'En la pantalla principal pulsa «Iniciar sesión», escribe tu correo y contraseña y haz clic en «Iniciar sesión».',
          'Al entrar verás «Menú → Resumen» y únicamente las opciones permitidas para tu rol y plan.'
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
    title: 'Catálogos, categorías, productos, diseño y código QR',
    summary: 'Cómo crear catálogos, insertar productos con SKU e imágenes, personalizar colores/logo y descargar tu código QR.',
    planBadge: 'Todos los planes (PDF en pagados)',
    audience: 'module',
    requiredModule: 'CATALOGS',
    route: '/app/catalogs',
    routeLabel: 'Ir a Catálogos',
    keywords: [
      'catalogo', 'producto', 'productos', 'insertar', 'agregar', 'crear', 'editar', 'categoria',
      'categorias', 'precio', 'sku', 'imagen', 'foto', 'fotos', 'borrar imagen', 'eliminar foto',
      'ingredientes', 'diseno', 'personalizar', 'colores', 'logo', 'logotipo', 'tema', 'fondo',
      'qr', 'codigo qr', 'publicar', 'despublicar', 'pausar', 'pdf', 'solo lectura', 'limite'
    ],
    rules: [
      'Límites por plan: Gratis (1 catálogo, 1 categoría, 5 productos), Estándar (1, 10, 100), Profesional (3, 20, 500) y Premium (ilimitados).',
      'El SKU se sugiere automáticamente (ej. PROD-00000001) y es único por negocio.',
      'Cada producto admite múltiples imágenes JPEG, PNG o WebP (máx. 5 MB); puedes eliminar fotos individuales y la siguiente pasa a ser principal.',
      'La personalización digital (colores, tipografía, logotipo, temas y fondos) está disponible en todos los planes desde Gratis (edición exclusiva del propietario).',
      'Despublicar un catálogo lo pasa a borrador sin perder productos ni imágenes.'
    ],
    steps: [
      {
        heading: 'Cómo insertar un producto',
        items: [
          'Ve a «Menú → Catálogos» y selecciona el catálogo que deseas editar.',
          'En la sección «Categorías», crea al menos una categoría si aún no tienes una.',
          'En la sección «Productos», llena Nombre, Precio, Categoría, SKU (autogenerado o manual), Descripción e Ingredientes.',
          'Guarda el producto y sube una o varias fotos si lo deseas.'
        ]
      },
      {
        heading: 'Cómo publicar y compartir tu código QR',
        items: [
          'Dentro del catálogo, pulsa «Publicar catálogo» para habilitar el enlace público.',
          'En «Menú → Resumen» o dentro del catálogo puedes usar «Ver catálogo», «Compartir enlace» o «Ver QR» para descargarlo.'
        ]
      }
    ],
    faqs: [
      {
        question: '¿Cómo elimino una sola foto de un producto?',
        answer: 'Dentro del editor del catálogo, haz clic en la «×» en la esquina superior derecha de la miniatura y confirma. Si era la foto principal, la siguiente tomará su lugar.'
      },
      {
        question: '¿Por qué un producto aparece en modo solo lectura?',
        answer: 'Ocurre si el negocio regresó al plan Gratis y supera el límite de productos de ese plan. No se borra ningún dato y al renovar se desbloquea la edición.'
      }
    ]
  },
  {
    id: 'pedidos-y-catalogo-publico',
    order: '03',
    moduleLabel: 'Pedidos',
    title: 'Pedidos, entregas a domicilio con mapa, estados y comandas',
    summary: 'Flujo completo de pedidos desde el catálogo público, dirección con mapa, costo de envío, estados y comandas para cocina.',
    planBadge: 'Estándar · Profesional · Premium',
    audience: 'module',
    requiredModule: 'ORDERS',
    route: '/app/orders',
    routeLabel: 'Ir a Pedidos',
    keywords: [
      'pedido', 'pedidos', 'orden', 'ordenes', 'comanda', 'cocina', 'estado', 'status', 'pendiente',
      'aceptar', 'preparacion', 'listo', 'entregado', 'cancelar', 'rechazar', 'domicilio', 'envio',
      'costo de envio', 'mapa', 'ubicacion', 'direccion', 'recoleccion', 'mesa', 'whatsapp', 'iva',
      'subtotal', 'ticket'
    ],
    rules: [
      'Los pedidos del catálogo público se guardan primero en estado Pendiente de confirmación antes de abrir WhatsApp; no dependen de que el cliente envíe el mensaje.',
      'El modal de confirmación desglosa Subtotal (base sin IVA), IVA (16 % incluido) y Total.',
      'En Entrega a domicilio se solicita dirección (editable o mediante mapa interactivo con geolocalización automática) y se permite ingresar el costo de envío.',
      'Flujo de estados: Pendiente → Aceptado → En preparación → Listo → Entregado (o Rechazado/Cancelado).',
      'Los pedidos de domicilio y recolección pueden cobrarse en Caja desde Listo, pero permanecen abiertos hasta marcarse como Entregado.'
    ],
    steps: [
      {
        heading: 'Cómo atender y avanzar un pedido',
        items: [
          'Ve a «Menú → Pedidos», filtra por estado, entrega o fecha y abre el pedido.',
          'Revisa artículos (haz clic en las miniaturas para ver la galería ampliada), notas por producto y notas generales.',
          'Imprime la Comanda para preparación y avanza los botones: Aceptar pedido → Comenzar preparación → Marcar como listo → Marcar entregado.'
        ]
      }
    ],
    faqs: [
      {
        question: '¿Cuáles son los estados de un pedido?',
        answer: 'Pendiente de confirmación, Aceptado, En preparación, Listo, Entregado, Rechazado y Cancelado.'
      },
      {
        question: '¿Por qué al dar clic en «Cobrar / Ticket en Caja» en un pedido Listo aparece un aviso?',
        answer: 'Porque en domicilio y recolección puedes cobrar anticipadamente desde Listo, pero el pedido seguirá abierto en Pedidos hasta marcarse como Entregado.'
      }
    ]
  },
  {
    id: 'inventario',
    order: '04',
    moduleLabel: 'Inventario',
    title: 'Control de existencias, entradas, salidas y stock bajo',
    summary: 'Administra existencias por producto, activa el descuento automático con pedidos y revisa el historial de movimientos.',
    planBadge: 'Profesional · Premium',
    audience: 'module',
    requiredModule: 'INVENTORY',
    route: '/app/inventory',
    routeLabel: 'Ir a Inventario',
    keywords: [
      'inventario', 'stock', 'existencias', 'entrada', 'salida', 'ajuste', 'movimientos', 'kardex',
      'minimo', 'bajo minimo', 'alerta', 'descontar', 'devolver', 'archivado', 'almacen'
    ],
    rules: [
      'El control automático de stock con pedidos comienza desactivado por defecto y cada negocio decide si lo activa.',
      'Si está activo: descuenta existencias al aceptar el pedido y las devuelve automáticamente si se cancela antes de entregar.',
      'Si se cancela después de entregar, conserva el saldo y genera un aviso interno para registrar una entrada manual.',
      'Las existencias y niveles mínimos nunca pueden ser negativos.'
    ],
    steps: [
      {
        heading: 'Cómo agregar un producto al inventario',
        items: [
          'Ve a «Menú → Inventario» y pulsa «+ Agregar producto».',
          'Selecciona el producto, captura existencia inicial, unidad (pza, kg, lt) y stock mínimo opcional.'
        ]
      },
      {
        heading: 'Cómo registrar entradas, salidas o ajustes',
        items: [
          'En «Menú → Inventario», selecciona el producto en la tabla de Existencias.',
          'En la sección «Movimientos» elige Entrada, Salida o Ajuste, indica la cantidad y una nota opcional, y pulsa «Registrar movimiento».'
        ]
      }
    ],
    faqs: [
      {
        question: '¿Por qué no me deja aceptar un pedido si tengo el control de stock activo?',
        answer: 'Porque alguno de los productos del pedido no está dado de alta en Inventario o no tiene existencias suficientes para cubrir la cantidad solicitada.'
      }
    ]
  },
  {
    id: 'caja-y-tickets',
    order: '05',
    moduleLabel: 'Caja',
    title: 'Cobros en Caja, múltiples cajas físicas, cortes Z y entrega de turno',
    summary: 'Registra pagos, administra múltiples cajas según tu plan (Profesional máx. 2, Premium máx. 10), genera cortes independientes y abre nuevas sesiones.',
    planBadge: 'Profesional (2 cajas) · Premium (10 cajas)',
    audience: 'module',
    requiredModule: 'CASHIER',
    route: '/app/cashier',
    routeLabel: 'Ir a Caja',
    keywords: [
      'caja', 'cajas', 'cobrar', 'cobro', 'pago', 'efectivo', 'tarjeta', 'terminal', 'transferencia', 'cambio',
      'ticket', 'imprimir', 'corte', 'corte z', 'corte del dia', 'arqueo', 'gaveta', 'fondo inicial', 'cobrados',
      'por cobrar', 'mesa', 'listo', 'entregado', 'nueva sesion', 'reaperturar', 'reapertura', 'entrega de responsabilidad',
      'relevo', 'turno', 'limite de cajas', 'administrar cajas', 'barra', 'terraza'
    ],
    rules: [
      'Límite de cajas físicas activas: Plan Profesional permite máximo 2 cajas y Plan Premium permite máximo 10 cajas (inicia con Caja Principal).',
      'Al generar un corte de caja (Corte Z), la caja queda cerrada e inmutable y bloquea nuevos cobros hasta pulsar «Abrir nueva sesión de caja».',
      'Cada nueva sesión queda vinculada al corte anterior, genera su propio corte independiente y el consolidado del día suma todos los cortes sin duplicar ventas ni pagos.',
      'Si otro cajero tiene una sesión activa en la misma caja física, no se duplica la sesión: el cajero entrante usa «Continuar sesión (entrega de turno)» con arqueo rápido de efectivo (esperado vs. contado al recibir) para deslindar responsabilidades.',
      'Entrega a domicilio y Recolección pueden cobrarse desde Listo o Entregado; Consumo en mesa solo en Entregado.'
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
        question: '¿Por qué no puedo cobrar un pedido de consumo en mesa si ya está en Listo?',
        answer: 'Por regla de negocio, los pedidos para consumo en el negocio (mesa) solo se habilitan para cobro en Caja una vez marcados como Entregado.'
      }
    ]
  },
  {
    id: 'dashboard-bi',
    order: '06',
    moduleLabel: 'Dashboard BI',
    title: 'Métricas ejecutivas, ventas, productos estrella e insights',
    summary: 'Interpreta los KPIs del negocio por periodo, ingresos cobrados vs. pendientes, horas pico y alertas operativas.',
    planBadge: 'Profesional · Premium',
    audience: 'module',
    requiredModule: 'DASHBOARD',
    route: '/app/dashboard',
    routeLabel: 'Ir a Dashboard BI',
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
      }
    ]
  },
  {
    id: 'equipo-y-roles',
    order: '07',
    moduleLabel: 'Equipo y roles',
    title: 'Invitaciones, roles por módulo y transferencia de propiedad',
    summary: 'Invita colaboradores, define permisos por módulo (cocina, caja, almacén), desactiva cuentas o transfiere la administración.',
    planBadge: 'Propietario · Prof. (5) · Prem. (10)',
    audience: 'owner',
    route: '/app/team',
    routeLabel: 'Ir a Equipo y roles',
    keywords: [
      'equipo', 'usuarios', 'miembros', 'invitar', 'invitacion', 'enlace', 'rol', 'roles', 'permisos',
      'cajero', 'cocinero', 'mesero', 'almacen', 'desactivar', 'reactivar', 'transferir', 'propietario',
      'administrador', 'owner', 'asientos'
    ],
    rules: [
      'Exclusivo del propietario (Administrador / OWNER).',
      'El cupo de asientos suma usuarios activos + invitaciones pendientes (Profesional: 5, Premium: 10, Gratis/Estándar: 1).',
      'Los roles personalizados permiten elegir exactamente qué módulos ve cada persona (Catálogos, Pedidos, Inventario, Caja, Dashboard BI).',
      'No se puede desactivar al propietario actual sin transferir primero la administración a otro miembro activo.'
    ],
    steps: [
      {
        heading: 'Cómo invitar a un colaborador',
        items: [
          'Ve a «Menú → Equipo y roles → Miembros» y pulsa «Invitar miembro».',
          'Ingresa su correo, selecciona su rol, genera el enlace de un solo uso (vigencia 7 días) y compárteselo.'
        ]
      },
      {
        heading: 'Cómo crear un rol personalizado',
        items: [
          'Ve a «Menú → Equipo y roles → Roles y permisos», pulsa «Crear rol» (o «Cargar roles sugeridos») y marca solo los módulos autorizados.'
        ]
      }
    ],
    faqs: [
      {
        question: '¿Qué pasa con mi equipo si mi plan baja a Gratis?',
        answer: 'Ningún miembro existente es expulsado ni borrado; solo se bloquean nuevas invitaciones mientras se supere el límite de 1 asiento.'
      }
    ]
  },
  {
    id: 'planes-pagos-y-gracia',
    order: '08',
    moduleLabel: 'Suscripción y pagos',
    title: 'Planes, Mercado Pago, transferencias, historial y periodo de gracia',
    summary: 'Conoce los precios y límites de cada plan, cómo pagar en MXN, revisar tu historial y cómo funciona la gracia al vencer.',
    planBadge: 'Propietario / Evaluación de planes',
    audience: 'public_and_owner',
    route: '/app/subscription',
    routeLabel: 'Ir a Suscripción y pagos',
    keywords: [
      'plan', 'planes', 'precio', 'precios', 'suscripcion', 'pago', 'pagos', 'historial de pagos',
      'mercado pago', 'oxxo', 'transferencia', 'referencia', 'dolares', 'usd', 'mxn', 'tipo de cambio',
      'vencimiento', 'gracia', 'extension', 'gratis', 'estandar', 'profesional', 'premium', 'renovar'
    ],
    rules: [
      'Planes: Gratis ($0), Estándar ($10 USD/mes), Profesional ($15 USD/mes) y Premium ($25 USD/mes), IVA incluido, pagaderos en MXN al tipo de cambio vigente.',
      'Puedes pagar con Mercado Pago (tarjeta u OXXO, acreditación automática) o transferencia manual (aprobación administrativa).',
      'Al vencer un plan pagado tienes 5 días de gracia base; si envías referencia de pago en el día 4 o 5, obtienes una única extensión de 3 días adicionales.',
      'Si vence la gracia sin pago aprobado, regresas a plan Gratis sin perder cuentas, productos ni historial.'
    ],
    steps: [
      {
        heading: 'Cómo mejorar o renovar tu plan',
        items: [
          'Ve a «Menú → Suscripción y pagos», selecciona el plan y los módulos que deseas activar.',
          'Elige Mercado Pago o Transferencia manual y completa el proceso. Puedes revisar tus comprobantes en «Menú → Historial de pagos».'
        ]
      }
    ],
    faqs: [
      {
        question: '¿Dónde consulto mis pagos anteriores?',
        answer: 'Como propietario, ve a «Menú → Historial de pagos» para ver todos tus pagos, método, tipo de cambio y estado.'
      },
      {
        question: '¿La referencia de transferencia activa el plan al instante?',
        answer: 'No. Queda en revisión y el plan se activa o renueva cuando administración aprueba la transferencia (si la envías en el día 4 o 5 de gracia, extiende 3 días tu plazo).'
      }
    ]
  },
  {
    id: 'datos-del-negocio-y-expansiones',
    order: '09',
    moduleLabel: 'Datos del negocio',
    title: 'Dirección del negocio, WhatsApp, redes sociales y expansiones',
    summary: 'Configura la identidad, dirección física, WhatsApp de pedidos, redes sociales y enciende o apaga módulos de tu plan.',
    planBadge: 'Propietario',
    audience: 'owner',
    route: '/app/business',
    routeLabel: 'Ir a Datos del negocio',
    keywords: [
      'negocio', 'datos del negocio', 'direccion', 'calle', 'colonia', 'codigo postal', 'ciudad',
      'estado', 'whatsapp', 'facebook', 'instagram', 'twitter', 'redes sociales', 'slug', 'enlace',
      'expansiones', 'modulos', 'activar modulo', 'desactivar modulo'
    ],
    rules: [
      'Solo el propietario (OWNER) puede modificar los datos del negocio o encender/apagar módulos de expansión.',
      'El identificador público (slug) es inmutable para que tus códigos QR impresos sigan funcionando siempre.',
      'Apagar un módulo en Expansiones o Suscripción y pagos nunca borra datos históricos.'
    ],
    steps: [
      {
        heading: 'Cómo actualizar dirección, WhatsApp y redes sociales',
        items: [
          'Ve a «Menú → Datos del negocio», completa la sección «Dirección del negocio», WhatsApp en formato internacional y redes sociales.',
          'Pulsa «Guardar datos del negocio».'
        ]
      },
      {
        heading: 'Cómo activar o desactivar módulos (Pedidos, Inventario, Caja, Dashboard BI)',
        items: [
          'Ve a «Menú → Suscripción y pagos», marca o desmarca los módulos incluidos en tu plan activo y pulsa «Guardar módulos». También puedes ver su estado en «Menú → Expansiones».'
        ]
      }
    ],
    faqs: [
      {
        question: '¿Puedo cambiar el enlace (slug) de mi negocio?',
        answer: 'No. El slug permanece inmutable tras el registro para proteger la vigencia de los códigos QR que ya hayas impreso.'
      }
    ]
  }
];

const STOPWORDS = new Set([
  'a', 'al', 'algo', 'ante', 'como', 'con', 'cual', 'cuales', 'cuando', 'de', 'del', 'desde',
  'donde', 'el', 'ella', 'en', 'entre', 'es', 'esa', 'ese', 'eso', 'esta', 'este', 'esto',
  'fue', 'ha', 'hacer', 'hago', 'hay', 'la', 'las', 'le', 'les', 'lo', 'los', 'me', 'mi', 'mis',
  'no', 'nos', 'o', 'para', 'pero', 'por', 'porque', 'puedo', 'que', 'quien', 'se', 'si', 'sin',
  'sobre', 'su', 'sus', 'te', 'tengo', 'tu', 'un', 'una', 'uno', 'unos', 'unas', 'y', 'ya', 'yo'
]);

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

export function searchHelpArticles(articles: HelpArticle[], rawQuery: string): HelpSearchOutcome {
  const normalizedQuery = normalizeText(rawQuery);
  if (!normalizedQuery) {
    return { kind: 'idle', results: [] };
  }

  const tokens = tokenize(rawQuery);
  if (!tokens.length) {
    return { kind: 'idle', results: [] };
  }

  const scored: HelpSearchResult[] = [];

  for (const article of articles) {
    const titleNorm = normalizeText(article.title);
    const moduleNorm = normalizeText(article.moduleLabel);
    const summaryNorm = normalizeText(article.summary);
    const keywordsNorm = article.keywords.map(normalizeText);
    const bodyNorm = normalizeText([
      ...article.rules,
      ...article.steps.flatMap(s => [s.heading, ...s.items]),
      ...article.faqs.flatMap(f => [f.question, f.answer])
    ].join(' '));

    let score = 0;

    if (titleNorm.includes(normalizedQuery) || moduleNorm.includes(normalizedQuery)) score += 30;
    if (summaryNorm.includes(normalizedQuery)) score += 18;
    if (bodyNorm.includes(normalizedQuery)) score += 12;

    for (const token of tokens) {
      if (moduleNorm === token || keywordsNorm.includes(token)) score += 14;
      else if (keywordsNorm.some(k => k.includes(token) || (token.length >= 4 && token.includes(k)))) score += 9;

      if (titleNorm.includes(token)) score += 10;
      if (summaryNorm.includes(token)) score += 6;
      if (bodyNorm.includes(token)) score += 4;
      else if (token.length >= 4) {
        const stem = token.slice(0, Math.max(4, token.length - 2));
        if (titleNorm.includes(stem) || keywordsNorm.some(k => k.includes(stem)) || bodyNorm.includes(stem)) {
          score += 2;
        }
      }
    }

    const matchedFaqs = article.faqs.filter(faq => {
      const faqNorm = normalizeText(`${faq.question} ${faq.answer}`);
      return faqNorm.includes(normalizedQuery) || tokens.some(t => faqNorm.includes(t));
    });

    if (matchedFaqs.length) {
      score += matchedFaqs.length * 5;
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
  const std = byCode('STANDARD');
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
    .map(p => p.price <= 0 ? `${p.name} ($0)` : `${p.name} ($${p.price} ${p.currency}/mes)`)
    .join(', ')}, IVA incluido, pagaderos en MXN al tipo de cambio vigente.`;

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
      return { ...article, rules };
    }
    return article;
  });
}
