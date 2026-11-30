import { Component, OnInit, signal } from '@angular/core';
import { Meta, Title } from '@angular/platform-browser';
import { RouterLink } from '@angular/router';
import { ApiService } from '../core/api.service';
import { PublicPlanSummary } from '../core/contracts';

@Component({
  selector: 'app-home-page',
  standalone: true,
  imports: [RouterLink],
  templateUrl: './home-page.html',
  styleUrl: './home-page.css',
})
export class HomePage implements OnInit {
  readonly freePlan = signal<PublicPlanSummary | null>(null);
  readonly paidPlans = signal<PublicPlanSummary[]>([]);

  readonly sectors = [
    'Restaurantes',
    'Cafeterías',
    'Taquerías',
    'Dark Kitchens',
    'Panaderías y Reposterías',
    'Food Trucks',
    'Bares y Bistrós',
    'Tiendas locales',
    'Salones y Estudios',
  ];

  constructor(private api: ApiService, private title: Title, private meta: Meta) {}

  async ngOnInit(): Promise<void> {
    this.title.setTitle('CatálogosQR · Menú QR Digital, Pedidos, Caja e Inventario para Restaurantes');
    this.meta.updateTag({
      name: 'description',
      content:
        'Crea tu catálogo QR digital personalizable desde gratis y opera pedidos en mesa o a domicilio con mapa, horarios de atención con calendario, administración de clientes, inventario, múltiples cajas con cortes Z, Dashboard BI y Centro de Ayuda con IA.',
    });

    void this.api.exchangeRateUsdMxn().catch(() => undefined);
    try {
      const plans = await this.api.publicPlans();
      this.freePlan.set(plans.find(plan => plan.code === 'FREE') ?? null);
      this.paidPlans.set(plans.filter(plan => plan.code !== 'FREE'));
    } catch {
      this.freePlan.set(null);
      this.paidPlans.set([]);
    }
  }

  productLimitText(): string {
    const limit = this.freePlan()?.productLimit;
    if (limit === undefined) return 'Consulta el límite vigente de tu plan';
    if (limit < 0) return 'Productos sin límite';
    if (limit === 1) return '1 producto';
    if (limit === 0) return '0 productos';
    return `Hasta ${limit} productos`;
  }

  howToStartText(): string {
    const limit = this.freePlan()?.productLimit;
    if (limit === undefined) return 'Añade categorías, precios, fotos y personaliza tu marca en minutos.';
    if (limit < 0) return 'Añade categorías y productos sin límite con tu logotipo y colores.';
    if (limit === 1) return 'Añade tu categoría, 1 producto y personaliza el estilo de tu marca.';
    return `Empieza con hasta ${limit} productos en el plan gratis y personaliza colores, logo y fondo.`;
  }

  customerLimitText(): string {
    const limit = this.freePlan()?.customerLimit;
    if (limit === undefined) return 'Módulo de clientes (hasta 10 + Público en General)';
    if (limit < 0) return 'Clientes ilimitados + Público en General';
    return `Hasta ${limit} clientes + Público en General`;
  }

  orderedModules(modules: string[] | null | undefined): string[] {
    if (!modules?.length) return [];
    const order = ['ORDERS', 'CUSTOMERS', 'INVENTORY', 'CASHIER', 'DASHBOARD'];
    const unique = Array.from(new Set(modules.map(m => m.toUpperCase())));
    return unique.sort((a, b) => {
      const ia = order.indexOf(a);
      const ib = order.indexOf(b);
      return (ia === -1 ? 99 : ia) - (ib === -1 ? 99 : ib);
    });
  }

  moduleFeatureText(code: string, plan: PublicPlanSummary): string {
    switch (code.toUpperCase()) {
      case 'ORDERS':
        return 'Pedidos en mesa, recolección y domicilio con mapa';
      case 'CUSTOMERS': {
        const lim = plan.customerLimit;
        if (lim !== undefined && lim < 0) return 'Directorio de clientes ilimitados + Público en General';
        const count = lim ?? (plan.code === 'STANDARD' ? 200 : plan.code === 'PROFESSIONAL' ? 400 : 10);
        return `Directorio de hasta ${count} clientes + Público en General`;
      }
      case 'INVENTORY':
        return 'Control de inventario y descuento automático';
      case 'CASHIER': {
        const regLimit = plan.cashRegisterLimit ?? (plan.code === 'PREMIUM' ? 10 : 2);
        return regLimit > 0
          ? `Caja POS con hasta ${regLimit} cajas físicas y cortes Z`
          : 'Caja POS con cortes Z';
      }
      case 'DASHBOARD':
        return 'Dashboard BI con ingresos, top productos, top clientes y horas pico';
      default:
        return `Módulo de ${code}`;
    }
  }
}
