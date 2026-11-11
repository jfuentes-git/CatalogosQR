import { Component, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { AuthService } from '../core/auth.service';
import { ProblemDetails } from '../core/contracts';

@Component({
  selector: 'app-auth-page', standalone: true, imports: [FormsModule, RouterLink],
  templateUrl: './auth-page.html', styleUrl: './auth-page.css',
})
export class AuthPage {
  readonly isRegister: () => boolean;
  email = '';
  password = '';
  displayName = '';
  businessName = '';
  readonly error = signal('');
  readonly busy = signal(false);
  readonly result = signal<Awaited<ReturnType<AuthService['register']>> | null>(null);

  constructor(route: ActivatedRoute, private auth: AuthService) {
    this.isRegister = () => route.snapshot.data['mode'] === 'register';
  }

  async submit(): Promise<void> {
    this.error.set(''); this.busy.set(true);
    try {
      if (this.isRegister()) {
        const result = await this.auth.register({ email: this.email.trim(), password: this.password, displayName: this.displayName.trim(), businessName: this.businessName.trim() });
        this.result.set(result);
      } else {
        await this.auth.login(this.email.trim(), this.password);
      }
    } catch (error: unknown) {
      const body = (error as { error?: ProblemDetails }).error;
      const messages = Object.values(body?.errors ?? {}).flat();
      this.error.set(messages.join(' ') || body?.detail || body?.title || 'No fue posible completar la solicitud. Revisa los datos e intenta de nuevo.');
    } finally { this.busy.set(false); }
  }
}
