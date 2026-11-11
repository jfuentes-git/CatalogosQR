import { Component, OnInit, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { RouterLink } from '@angular/router';
import { ApiService } from '../core/api.service';
import { TenantModuleSummary } from '../core/contracts';

@Component({selector:'app-modules-page',standalone:true,imports:[DatePipe,RouterLink],templateUrl:'./modules-page.html',styleUrl:'./modules-page.css'})
export class ModulesPage implements OnInit {
  readonly modules = signal<TenantModuleSummary[]>([]); readonly loading = signal(true); readonly error = signal('');
  constructor(private api: ApiService) {}
  async ngOnInit(): Promise<void> { try { this.modules.set(await this.api.currentModules()); } catch { this.error.set('No se pudieron consultar las expansiones de este negocio.'); } finally { this.loading.set(false); } }
  description(code:string):string { return code === 'INVENTORY' ? 'Control de existencias, entradas, salidas, ajustes e historial de movimientos.' : 'Recibe solicitudes desde tu catálogo, confirma y administra su preparación.'; }
  label(module:TenantModuleSummary):string { return module.isAvailable ? 'Activo' : module.status === 'Suspended' ? 'Suspendido' : module.status === 'NotSubscribed' ? 'Disponible con activación' : 'Pendiente de activación'; }
}
