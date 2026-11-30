import { DatePipe } from '@angular/common';
import { Component, OnInit, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ApiService } from '../core/api.service';
import { AdminSubscriptionItem, ProblemDetails } from '../core/contracts';

@Component({
  selector: 'app-admin-subscriptions-page', standalone: true, imports: [DatePipe, FormsModule],
  templateUrl: './admin-subscriptions-page.html', styleUrl: './admin-subscriptions-page.css',
})
export class AdminSubscriptionsPage implements OnInit {
  readonly items = signal<AdminSubscriptionItem[]>([]); readonly loading = signal(true); readonly error = signal(''); readonly busyId = signal('');
  readonly reasons: Record<string, string> = {};
  constructor(private api: ApiService) {}
  async ngOnInit(): Promise<void> { await this.load(); }
  async change(item: AdminSubscriptionItem, status: string): Promise<void> {
    const prompt = status === 'Active'
      ? `¿Habilitar nuevamente ${item.businessName} en su plan vigente (${item.planCode})?`
      : `¿Cambiar ${item.businessName} a ${this.label(status)}?`;
    if (!globalThis.confirm(prompt)) return;
    this.busyId.set(item.id); this.error.set('');
    try { await this.api.changeSubscriptionStatus(item.id, status, this.reasons[item.id]?.trim()); this.reasons[item.id] = ''; await this.load(); }
    catch (error: unknown) { const body = (error as { error?: ProblemDetails }).error; this.error.set(body?.detail || body?.title || 'No se pudo cambiar el estado de la suscripción.'); }
    finally { this.busyId.set(''); }
  }
  label(status: string): string { return ({ Active: 'Activa', PendingActivation: 'Pendiente', Suspended: 'Suspendida', Canceled: 'Cancelada', Expired: 'Vencida' } as Record<string, string>)[status] ?? status; }
  private async load(): Promise<void> { this.loading.set(true); try { this.items.set(await this.api.adminSubscriptions()); } catch (error: unknown) { const status = (error as { status?: number }).status; this.error.set(status === 401 || status === 403 ? 'Acceso restringido. Inicia sesión con una cuenta de superadministrador.' : 'No se pudieron consultar las suscripciones.'); } finally { this.loading.set(false); } }
}
