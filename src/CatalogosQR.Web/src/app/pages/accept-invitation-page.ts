import { Component, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { ApiService } from '../core/api.service';
import { AuthService } from '../core/auth.service';
import { ProblemDetails } from '../core/contracts';

@Component({ selector: 'app-accept-invitation-page', standalone: true, imports: [FormsModule, RouterLink], templateUrl: './accept-invitation-page.html', styleUrl: './accept-invitation-page.css' })
export class AcceptInvitationPage {
  readonly token: string;
  readonly done = signal(false); readonly busy = signal(false); readonly error = signal('');
  email = ''; displayName = ''; password = '';
  constructor(route: ActivatedRoute, private api: ApiService, readonly auth: AuthService) { this.token = route.snapshot.queryParamMap.get('token') ?? ''; }
  async accept(): Promise<void> {
    if (!this.token) { this.error.set('El enlace no contiene un token válido. Solicita otra invitación al propietario.'); return; }
    this.busy.set(true); this.error.set('');
    try { await this.api.acceptTenantInvitation({ token: this.token, email: this.email.trim(), displayName: this.displayName.trim(), password: this.password }); this.done.set(true); }
    catch (error: unknown) { const body = (error as { error?: ProblemDetails }).error; this.error.set(body?.detail || body?.title || 'No se pudo aceptar la invitación.'); }
    finally { this.busy.set(false); }
  }
  async acceptExisting(): Promise<void> {
    if (!this.token) return;
    this.busy.set(true); this.error.set('');
    try { await this.api.acceptExistingTenantInvitation(this.token); this.done.set(true); }
    catch (error: unknown) { const body = (error as { error?: ProblemDetails }).error; this.error.set(body?.detail || body?.title || 'No se pudo aceptar la invitación con la cuenta abierta.'); }
    finally { this.busy.set(false); }
  }
}
