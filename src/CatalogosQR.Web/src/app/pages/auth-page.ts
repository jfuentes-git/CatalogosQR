import { Component, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { AuthService } from '../core/auth.service';
import { ProblemDetails } from '../core/contracts';

type AuthMode = 'login' | 'register' | 'forgot-password' | 'reset-password';

@Component({
  selector: 'app-auth-page', standalone: true, imports: [FormsModule, RouterLink],
  templateUrl: './auth-page.html', styleUrl: './auth-page.css',
})
export class AuthPage {
  readonly mode: () => AuthMode;
  email = '';
  password = '';
  confirmPassword = '';
  displayName = '';
  businessName = '';
  resetToken = '';
  readonly error = signal('');
  readonly successMessage = signal('');
  readonly busy = signal(false);
  readonly result = signal<Awaited<ReturnType<AuthService['register']>> | null>(null);

  constructor(route: ActivatedRoute, private auth: AuthService) {
    this.mode = () => (route.snapshot.data['mode'] as AuthMode) || 'login';
    if (this.mode() === 'reset-password') {
      this.email = (route.snapshot.queryParamMap.get('email') || '').trim();
      this.resetToken = (route.snapshot.queryParamMap.get('token') || '').trim();
    }
  }

  isRegister(): boolean { return this.mode() === 'register'; }
  isForgot(): boolean { return this.mode() === 'forgot-password'; }
  isReset(): boolean { return this.mode() === 'reset-password'; }
  hasValidResetLink(): boolean { return Boolean(this.email.trim() && this.resetToken.trim()); }

  async submit(): Promise<void> {
    this.error.set('');
    this.successMessage.set('');

    if (this.isReset()) {
      if (!this.hasValidResetLink()) {
        this.error.set('El enlace de recuperación está incompleto o es inválido. Solicita uno nuevo.');
        return;
      }
      if (this.password !== this.confirmPassword) {
        this.error.set('Las contraseñas no coinciden. Verifica ambos campos.');
        return;
      }
    }

    this.busy.set(true);
    try {
      if (this.isRegister()) {
        const result = await this.auth.register({
          email: this.email.trim(),
          password: this.password,
          displayName: this.displayName.trim(),
          businessName: this.businessName.trim()
        });
        this.result.set(result);
      } else if (this.isForgot()) {
        const res = await this.auth.forgotPassword(this.email.trim());
        this.successMessage.set(res.message);
      } else if (this.isReset()) {
        const res = await this.auth.resetPassword(this.email.trim(), this.resetToken.trim(), this.password);
        this.successMessage.set(res.message);
        this.password = '';
        this.confirmPassword = '';
      } else {
        await this.auth.login(this.email.trim(), this.password);
      }
    } catch (error: unknown) {
      const body = (error as { error?: ProblemDetails }).error;
      const messages = Object.values(body?.errors ?? {}).flat();
      this.error.set(messages.join(' ') || body?.detail || body?.title || 'No fue posible completar la solicitud. Revisa los datos e intenta de nuevo.');
    } finally {
      this.busy.set(false);
    }
  }
}
