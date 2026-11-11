import { Injectable, signal } from '@angular/core';
import { Router } from '@angular/router';
import { HttpClient } from '@angular/common/http';
import { firstValueFrom } from 'rxjs';
import { environment } from '../../environments/environment';
import { RegisterRequest, RegisterResult, TokenResponse } from './contracts';

const tokenKey = 'catalogosqr.access-token';

@Injectable({ providedIn: 'root' })
export class AuthService {
  readonly isAuthenticated = signal(!!sessionStorage.getItem(tokenKey));
  readonly isPlatformAdmin = signal(false);

  constructor(private http: HttpClient, private router: Router) {}

  async login(email: string, password: string): Promise<void> {
    const response = await firstValueFrom(this.http.post<TokenResponse>(`${environment.apiBaseUrl}/api/identity/login?useCookies=false`, { email, password }));
    sessionStorage.setItem(tokenKey, response.accessToken);
    this.isAuthenticated.set(true);
    await this.checkAdminAccess();
    await this.router.navigateByUrl(this.isPlatformAdmin() ? '/admin/payments' : '/app');
  }

  async checkAdminAccess(): Promise<boolean> {
    if (!this.isAuthenticated()) return false;
    try {
      await firstValueFrom(this.http.get(`${environment.apiBaseUrl}/api/payments/admin/pending`));
      this.isPlatformAdmin.set(true);
    } catch {
      this.isPlatformAdmin.set(false);
    }
    return this.isPlatformAdmin();
  }

  async register(request: RegisterRequest): Promise<RegisterResult> {
    return firstValueFrom(this.http.post<RegisterResult>(`${environment.apiBaseUrl}/api/auth/register`, request));
  }

  logout(): void {
    sessionStorage.removeItem(tokenKey);
    this.isAuthenticated.set(false);
    this.isPlatformAdmin.set(false);
    void this.router.navigateByUrl('/');
  }

}

export { tokenKey };
