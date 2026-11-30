import { Component, HostListener, OnInit, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { NavigationEnd, Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { AuthService } from '../core/auth.service';
import { ApiService } from '../core/api.service';
import { PendingTenantInvitation, ProblemDetails, SubscriptionSummary } from '../core/contracts';
import { ContextualHelpPanel } from '../shared/contextual-help-panel';
import { SupportAssistantWidget } from '../shared/support-assistant-widget';

@Component({
  selector: 'app-shell',
  standalone: true,
  imports: [RouterLink, RouterLinkActive, RouterOutlet, DatePipe, SupportAssistantWidget, ContextualHelpPanel],
  templateUrl: './app-shell.html',
  styleUrl: './app-shell.css'
})
export class AppShell implements OnInit {
  readonly subscription = signal<SubscriptionSummary | null>(null);
  readonly pendingInvitations = signal<PendingTenantInvitation[]>([]);
  readonly invitationError = signal('');
  readonly invitationMessage = signal('');
  readonly invitationActionId = signal<string | null>(null);
  readonly mobileMenuOpen = signal(false);
  readonly supportOpen = signal(false);
  readonly supportMinimized = signal(false);
  readonly contextualHelpOpen = signal(false);
  readonly currentUrl = signal('/app');

  constructor(
    readonly auth: AuthService,
    readonly api: ApiService,
    private router: Router
  ) {
    this.currentUrl.set(this.router.url || '/app');
    this.router.events.subscribe(event => {
      if (event instanceof NavigationEnd) {
        this.currentUrl.set(event.urlAfterRedirects || event.url || '/app');
        this.closeMobileMenu();
      }
    });
  }

  @HostListener('window:keydown.escape')
  onEscape(): void {
    if (this.contextualHelpOpen()) {
      this.contextualHelpOpen.set(false);
      return;
    }
    if (this.mobileMenuOpen()) {
      this.closeMobileMenu();
    }
  }

  toggleMobileMenu(): void {
    this.mobileMenuOpen.update(open => !open);
  }

  closeMobileMenu(): void {
    this.mobileMenuOpen.set(false);
  }

  toggleSupportAssistant(): void {
    this.contextualHelpOpen.set(false);
    this.supportOpen.update(open => {
      const next = !open;
      if (next) this.supportMinimized.set(false);
      return next;
    });
  }

  minimizeSupportAssistant(): void {
    this.supportOpen.set(false);
    this.supportMinimized.set(true);
  }

  hasMinimizedSupportChat(): boolean {
    if (this.supportMinimized()) return true;
    try {
      const raw = sessionStorage.getItem('catalogosqr.support-chat');
      if (!raw) return false;
      const parsed = JSON.parse(raw) as { messages?: unknown[] };
      return Array.isArray(parsed.messages) && parsed.messages.length > 1;
    } catch {
      return false;
    }
  }

  toggleContextualHelp(): void {
    this.supportOpen.set(false);
    this.contextualHelpOpen.update(open => !open);
  }

  openSupportFromContextual(): void {
    this.contextualHelpOpen.set(false);
    this.supportMinimized.set(false);
    this.supportOpen.set(true);
  }

  async ngOnInit(): Promise<void> {
    // Refresh the persisted reference rate opportunistically after sign-in;
    // a provider outage must not prevent the tenant from using the app.
    void this.api.exchangeRateUsdMxn().catch(() => undefined);
    try {
      const profile = await this.api.refreshProfile();
      if (profile.isDeactivated) {
        this.auth.logout();
        return;
      }
      this.auth.isPlatformAdmin.set(profile.isPlatformAdmin);
    } catch {}
    try { this.subscription.set(await this.api.currentSubscription()); } catch { this.subscription.set(null); }
    try { await this.api.refreshCurrentModules(); } catch {}
    try { this.pendingInvitations.set(await this.api.pendingTenantInvitations()); } catch { this.pendingInvitations.set([]); }
  }

  userInitials(): string {
    const profile = this.api.currentProfile();
    const source = (profile?.displayName || profile?.email || 'U').trim();
    const parts = source.split(/\s+/).filter(Boolean);
    if (parts.length >= 2) {
      return (parts[0][0] + parts[1][0]).toUpperCase();
    }
    return source.slice(0, 1).toUpperCase();
  }

  userDisplayName(): string {
    const profile = this.api.currentProfile();
    return profile?.displayName?.trim() || profile?.email || 'Mi cuenta';
  }

  userRoleLabel(): string {
    const profile = this.api.currentProfile();
    if (!profile) return '';
    if (profile.isPlatformAdmin && !profile.tenantId) return 'Superadmin';
    if (profile.isOwner) return 'Owner · Administrador';
    return profile.roleName ? `Member · ${profile.roleName}` : 'Member';
  }

  async acceptInvitation(id: string): Promise<void> {
    this.invitationActionId.set(id); this.invitationError.set(''); this.invitationMessage.set('');
    try {
      await this.api.acceptPendingTenantInvitation(id);
      this.pendingInvitations.update(items => items.filter(item => item.invitationId !== id));
      try { this.subscription.set(await this.api.currentSubscription()); } catch { this.subscription.set(null); }
      try { await this.api.refreshCurrentModules(); } catch {}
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
