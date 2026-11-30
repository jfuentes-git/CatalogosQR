import { Injectable, signal } from '@angular/core';
import { Router } from '@angular/router';
import { HttpClient } from '@angular/common/http';
import { firstValueFrom } from 'rxjs';
import { environment } from '../../environments/environment';
import { RegisterRequest, RegisterResult, TokenResponse } from './contracts';
import { ApiService } from './api.service';

const tokenKey = 'catalogosqr.access-token';

@Injectable({ providedIn: 'root' })
export class AuthService {
  readonly isAuthenticated = signal(!!(sessionStorage.getItem(tokenKey) || localStorage.getItem(tokenKey)));
  readonly isPlatformAdmin = signal(false);

  constructor(private http: HttpClient, private router: Router, private api: ApiService) {}

  async login(email: string, password: string): Promise<void> {
    const response = await firstValueFrom(this.http.post<TokenResponse>(`${environment.apiBaseUrl}/api/identity/login?useCookies=false`, { email, password }));
    sessionStorage.setItem(tokenKey, response.accessToken);
    localStorage.setItem(tokenKey, response.accessToken);
    sessionStorage.setItem('catalogosqr.user-email', email);
    localStorage.setItem('catalogosqr.user-email', email);
    this.isAuthenticated.set(true);

    try {
      const profile = await this.api.refreshProfile();
      if (profile.isDeactivated) {
        this.clearTokens();
        throw {
          error: {
            title: 'Cuenta desactivada',
            detail: 'Tu cuenta ha sido desactivada. Contacta al administrador del negocio para que reactive tu acceso.'
          }
        };
      }
      this.isPlatformAdmin.set(profile.isPlatformAdmin);
      if (profile.isPlatformAdmin) {
        await this.router.navigateByUrl('/admin/payments');
        return;
      }
      try { await this.api.refreshCurrentModules(); } catch {}
      await this.router.navigateByUrl(profile.isOwner || this.api.hasRoleModule('CATALOGS') ? '/app' : this.api.firstAllowedRoute());
    } catch (error) {
      if ((error as { error?: { title?: string } })?.error?.title === 'Cuenta desactivada') {
        throw error;
      }
      await this.checkAdminAccess();
      await this.router.navigateByUrl(this.isPlatformAdmin() ? '/admin/payments' : '/app');
    }
  }

  async checkAdminAccess(): Promise<boolean> {
    if (!this.isAuthenticated()) return false;
    try {
      const profile = await this.api.refreshProfile();
      this.isPlatformAdmin.set(profile.isPlatformAdmin);
    } catch {
      this.isPlatformAdmin.set(false);
    }
    return this.isPlatformAdmin();
  }

  async register(request: RegisterRequest): Promise<RegisterResult> {
    return firstValueFrom(this.http.post<RegisterResult>(`${environment.apiBaseUrl}/api/auth/register`, request));
  }

  async forgotPassword(email: string): Promise<{ message: string }> {
    return firstValueFrom(this.http.post<{ message: string }>(`${environment.apiBaseUrl}/api/auth/forgot-password`, { email }));
  }

  async resetPassword(email: string, token: string, newPassword: string): Promise<{ message: string }> {
    return firstValueFrom(this.http.post<{ message: string }>(`${environment.apiBaseUrl}/api/auth/reset-password`, { email, token, newPassword }));
  }

  logout(): void {
    this.clearTokens();
    void this.router.navigateByUrl('/');
  }

  private clearTokens(): void {
    sessionStorage.removeItem(tokenKey);
    localStorage.removeItem(tokenKey);
    sessionStorage.removeItem('catalogosqr.user-email');
    localStorage.removeItem('catalogosqr.user-email');
    sessionStorage.removeItem('catalogosqr.support-chat');
    this.isAuthenticated.set(false);
    this.isPlatformAdmin.set(false);
    this.api.clearSessionState();
  }

}

export { tokenKey };
