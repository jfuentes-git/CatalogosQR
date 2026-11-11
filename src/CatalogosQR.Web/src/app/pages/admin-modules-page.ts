import { DatePipe } from '@angular/common';
import { Component, OnInit, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ApiService } from '../core/api.service';
import { AdminModuleSubscriptionSummary, ProblemDetails } from '../core/contracts';

@Component({ selector: 'app-admin-modules-page', standalone: true, imports: [DatePipe, FormsModule], templateUrl: './admin-modules-page.html', styleUrl: './admin-modules-page.css' })
export class AdminModulesPage implements OnInit {
  readonly items = signal<AdminModuleSubscriptionSummary[]>([]); readonly loading = signal(true); readonly error = signal(''); readonly busy = signal('');
  readonly reasons: Record<string, string> = {};
  constructor(private api: ApiService) {}
  async ngOnInit(): Promise<void> { await this.load(); }
  key(item: AdminModuleSubscriptionSummary): string { return `${item.tenantId}:${item.moduleCode}`; }
  async set(item: AdminModuleSubscriptionSummary, active: boolean): Promise<void> {
    const key = this.key(item);
    if (active && !item.hasActivePremium) {
      this.error.set(`${item.businessName} no puede recibir una expansión: requiere Premium vigente.`);
      return;
    }
    if (!globalThis.confirm(`${active ? 'Activar' : 'Suspender'} ${item.moduleName} para ${item.businessName}?`)) return;
    this.busy.set(key); this.error.set('');
    try { await this.api.setAdminModuleSubscription(item.tenantId, item.moduleCode, active, this.reasons[key]?.trim()); await this.load(); }
    catch (error: unknown) { const body = (error as { error?: ProblemDetails }).error; this.error.set(body?.detail || body?.title || 'No se pudo actualizar la expansión.'); }
    finally { this.busy.set(''); }
  }
  status(value: string): string { return ({ Active: 'Activo', Suspended: 'Suspendido', Expired: 'Vencido', Canceled: 'Cancelado', NotSubscribed: 'Sin activar' } as Record<string, string>)[value] ?? value; }
  planStatus(item: AdminModuleSubscriptionSummary): string {
    if (!item.currentPlanCode) return 'Sin suscripción';
    const planName = item.currentPlanCode === 'FREE' ? 'Free' : item.currentPlanCode;
    return `${planName} · ${this.status(item.currentPlanStatus ?? 'Sin estado')}`;
  }
  activationMessage(item: AdminModuleSubscriptionSummary): string {
    if (item.hasActivePremium) return '';
    if (item.currentPlanCode === 'FREE') return 'Requiere cambiar a Premium y validar que siga vigente.';
    if (item.currentPlanStatus === 'Expired') return 'Premium vencido; renueva la suscripción antes de activar.';
    return 'Requiere una suscripción Premium vigente.';
  }
  private async load(): Promise<void> { this.loading.set(true); try { this.items.set(await this.api.adminModuleSubscriptions()); } catch (error: unknown) { const body = (error as { error?: ProblemDetails }).error; this.error.set(body?.detail || 'No se pudo consultar la administración de expansiones.'); } finally { this.loading.set(false); } }
}
