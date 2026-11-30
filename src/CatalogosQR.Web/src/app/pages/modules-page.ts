import { Component, OnInit, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { RouterLink } from '@angular/router';
import { ApiService } from '../core/api.service';
import { TenantModuleSummary } from '../core/contracts';

@Component({
  selector: 'app-modules-page',
  standalone: true,
  imports: [DatePipe, RouterLink],
  templateUrl: './modules-page.html',
  styleUrl: './modules-page.css'
})
export class ModulesPage implements OnInit {
  readonly modules = signal<TenantModuleSummary[]>([]);
  readonly loading = signal(true);
  readonly error = signal('');

  constructor(private api: ApiService) {}

  async ngOnInit(): Promise<void> {
    try {
      this.modules.set(await this.api.currentModules());
    } catch {
      this.error.set('No se pudieron consultar las expansiones de este negocio.');
    } finally {
      this.loading.set(false);
    }
  }

  icon(code: string): string {
    return code === 'INVENTORY' ? '▦' : code === 'CASHIER' ? '💵' : code === 'DASHBOARD' ? '📊' : code === 'CUSTOMERS' ? '👥' : '✉';
  }

  routeFor(code: string): string {
    return code === 'INVENTORY' ? '/app/inventory' : code === 'CASHIER' ? '/app/cashier' : code === 'DASHBOARD' ? '/app/dashboard' : code === 'CUSTOMERS' ? '/app/customers' : '/app/orders';
  }

  description(code: string): string {
    if (code === 'INVENTORY') return 'Control de existencias, entradas, salidas, ajustes e historial de movimientos.';
    if (code === 'CASHIER') return 'Cobro de pedidos en caja (efectivo, terminal o transferencia), emisión de tickets y corte del día.';
    if (code === 'DASHBOARD') return 'Tablero ejecutivo con KPIs de ingresos, ticket promedio, productos estrella, horas pico e insights.';
    if (code === 'CUSTOMERS') return 'Directorio de clientes del negocio, correo para promociones, historial de consumo, estado y antigüedad.';
    return 'Recibe solicitudes desde tu catálogo, confirma y administra su preparación.';
  }

  label(module: TenantModuleSummary): string {
    if (!module.isIncludedInPlan) return 'No incluido en tu plan actual';
    if (module.isAvailable) return 'Activo';
    return 'Deshabilitado actualmente';
  }
}
