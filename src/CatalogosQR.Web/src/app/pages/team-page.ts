import { Component, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { ApiService } from '../core/api.service';
import { ProblemDetails, SubscriptionSummary, TenantInvitationResult } from '../core/contracts';

@Component({ selector: 'app-team-page', standalone: true, imports: [FormsModule, DatePipe], templateUrl: './team-page.html', styleUrl: './team-page.css' })
export class TeamPage {
  readonly subscription = signal<SubscriptionSummary | null>(null);
  readonly invitation = signal<TenantInvitationResult | null>(null);
  readonly busy = signal(false); readonly error = signal(''); readonly message = signal('');
  email = '';
  constructor(private api: ApiService) { void this.load(); }
  async load(): Promise<void> { try { this.subscription.set(await this.api.currentSubscription()); } catch { this.error.set('No se pudo consultar el límite de usuarios del plan.'); } }
  async create(): Promise<void> {
    if (!this.email.trim()) return;
    this.busy.set(true); this.error.set(''); this.message.set(''); this.invitation.set(null);
    try { this.invitation.set(await this.api.createTenantInvitation(this.email.trim())); }
    catch (error: unknown) { const body = (error as { error?: ProblemDetails }).error; this.error.set(body?.detail || body?.title || 'No se pudo crear la invitación. Solo el propietario puede invitar personas.'); }
    finally { this.busy.set(false); }
  }
  inviteUrl(): string { const token = this.invitation()?.token; return token ? `${globalThis.location.origin}/accept-invitation?token=${encodeURIComponent(token)}` : ''; }
  async copy(): Promise<void> { try { await navigator.clipboard.writeText(this.inviteUrl()); this.message.set('Enlace copiado. Compártelo directamente con la persona invitada.'); } catch { this.message.set('Copia el enlace del campo y compártelo directamente con la persona invitada.'); } }
}
