import { Component, OnInit, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { AuthService } from '../core/auth.service';
import { ApiService } from '../core/api.service';
import { PendingTenantInvitation, ProblemDetails, SubscriptionSummary } from '../core/contracts';

@Component({ selector: 'app-shell', standalone: true, imports: [RouterLink, RouterLinkActive, RouterOutlet, DatePipe], templateUrl: './app-shell.html', styleUrl: './app-shell.css' })
export class AppShell implements OnInit {
  readonly subscription = signal<SubscriptionSummary | null>(null);
  readonly pendingInvitations = signal<PendingTenantInvitation[]>([]);
  readonly invitationError = signal('');
  readonly invitationMessage = signal('');
  readonly invitationActionId = signal<string | null>(null);
  constructor(readonly auth: AuthService, private api: ApiService) {}
  async ngOnInit(): Promise<void> {
    // Refresh the persisted reference rate opportunistically after sign-in;
    // a provider outage must not prevent the tenant from using the app.
    void this.api.exchangeRateUsdMxn().catch(() => undefined);
    try { this.subscription.set(await this.api.currentSubscription()); } catch { this.subscription.set(null); }
    try { this.pendingInvitations.set(await this.api.pendingTenantInvitations()); } catch { this.pendingInvitations.set([]); }
  }
  async acceptInvitation(id: string): Promise<void> {
    this.invitationActionId.set(id); this.invitationError.set(''); this.invitationMessage.set('');
    try {
      await this.api.acceptPendingTenantInvitation(id);
      this.pendingInvitations.update(items => items.filter(item => item.invitationId !== id));
      try { this.subscription.set(await this.api.currentSubscription()); } catch { this.subscription.set(null); }
      this.invitationMessage.set('Te uniste al negocio. Ya puedes acceder a su espacio de trabajo.');
    } catch (error: unknown) {
      const body = (error as { error?: ProblemDetails }).error;
      this.invitationError.set(body?.detail || body?.title || 'No fue posible aceptar la invitación.');
    } finally { this.invitationActionId.set(null); }
  }
  async rejectInvitation(id: string): Promise<void> {
    this.invitationActionId.set(id); this.invitationError.set(''); this.invitationMessage.set('');
    try {
      await this.api.rejectPendingTenantInvitation(id);
      this.pendingInvitations.update(items => items.filter(item => item.invitationId !== id));
      this.invitationMessage.set('Invitación rechazada.');
    } catch (error: unknown) {
      const body = (error as { error?: ProblemDetails }).error;
      this.invitationError.set(body?.detail || body?.title || 'No fue posible rechazar la invitación.');
    } finally { this.invitationActionId.set(null); }
  }
}
