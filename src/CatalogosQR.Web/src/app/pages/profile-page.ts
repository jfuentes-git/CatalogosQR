import { Component, OnInit, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ApiService } from '../core/api.service';
import { ProblemDetails, UserProfileSummary } from '../core/contracts';

@Component({
  selector: 'app-profile-page',
  standalone: true,
  imports: [FormsModule],
  templateUrl: './profile-page.html',
  styleUrl: './profile-page.css'
})
export class ProfilePage implements OnInit {
  readonly profile = signal<UserProfileSummary | null>(null);
  readonly loading = signal(true);
  readonly savingProfile = signal(false);
  readonly profileMessage = signal('');
  readonly profileError = signal('');

  readonly savingPassword = signal(false);
  readonly passwordMessage = signal('');
  readonly passwordError = signal('');

  displayName = '';
  phoneNumber = '';
  jobTitle = '';

  currentPassword = '';
  newPassword = '';
  confirmPassword = '';

  private readonly moduleLabels: Record<string, string> = {
    CATALOGS: 'Catálogos',
    ORDERS: 'Pedidos',
    INVENTORY: 'Inventario',
    CASHIER: 'Caja',
    DASHBOARD: 'Dashboard BI'
  };

  constructor(private api: ApiService) {}

  async ngOnInit(): Promise<void> {
    this.loading.set(true);
    try {
      const p = await this.api.refreshProfile();
      this.profile.set(p);
      this.displayName = p.displayName;
      this.phoneNumber = p.phoneNumber ?? '';
      this.jobTitle = p.jobTitle ?? '';
    } catch {
      this.profileError.set('No se pudo cargar la información de tu perfil.');
    } finally {
      this.loading.set(false);
    }
  }

  moduleLabel(code: string): string {
    return this.moduleLabels[code.toUpperCase()] ?? code;
  }

  async saveProfile(): Promise<void> {
    if (!this.displayName.trim()) return;
    this.savingProfile.set(true);
    this.profileMessage.set('');
    this.profileError.set('');
    try {
      const updated = await this.api.updateProfile({
        displayName: this.displayName.trim(),
        phoneNumber: this.phoneNumber.trim() || null,
        jobTitle: this.jobTitle.trim() || null
      });
      this.profile.set(updated);
      this.profileMessage.set('Tus datos de perfil se actualizaron correctamente.');
    } catch (error: unknown) {
      const body = (error as { error?: ProblemDetails }).error;
      const messages = Object.values(body?.errors ?? {}).flat();
      this.profileError.set(messages.join(' ') || body?.detail || body?.title || 'No se pudieron guardar los cambios.');
    } finally {
      this.savingProfile.set(false);
    }
  }

  async changePassword(): Promise<void> {
    this.passwordMessage.set('');
    this.passwordError.set('');
    if (this.newPassword !== this.confirmPassword) {
      this.passwordError.set('La nueva contraseña y su confirmación no coinciden.');
      return;
    }
    this.savingPassword.set(true);
    try {
      await this.api.changePassword({
        currentPassword: this.currentPassword,
        newPassword: this.newPassword
      });
      this.currentPassword = '';
      this.newPassword = '';
      this.confirmPassword = '';
      this.passwordMessage.set('Tu contraseña se actualizó correctamente.');
    } catch (error: unknown) {
      const body = (error as { error?: ProblemDetails }).error;
      const messages = Object.values(body?.errors ?? {}).flat();
      this.passwordError.set(messages.join(' ') || body?.detail || body?.title || 'No se pudo actualizar la contraseña. Verifica tu contraseña actual.');
    } finally {
      this.savingPassword.set(false);
    }
  }
}
