import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { AuthService } from './auth.service';
import { ApiService } from './api.service';

export const authGuard: CanActivateFn = () => {
  const auth = inject(AuthService);
  return auth.isAuthenticated() || inject(Router).createUrlTree(['/login']);
};

export const adminGuard: CanActivateFn = async () => {
  const auth = inject(AuthService);
  if (!auth.isAuthenticated()) return inject(Router).createUrlTree(['/login']);
  return await auth.checkAdminAccess() || inject(Router).createUrlTree(['/app']);
};

export const ownerGuard: CanActivateFn = async () => {
  const auth = inject(AuthService);
  const api = inject(ApiService);
  const router = inject(Router);
  if (!auth.isAuthenticated()) return router.createUrlTree(['/login']);
  if (!api.profileLoaded()) {
    try { await api.refreshProfile(); } catch { return router.createUrlTree(['/login']); }
  }
  return api.isTenantOwner() ? true : router.createUrlTree([api.firstAllowedRoute()]);
};

export function moduleGuard(moduleCode: string): CanActivateFn {
  return async () => {
    const auth = inject(AuthService);
    const api = inject(ApiService);
    const router = inject(Router);
    if (!auth.isAuthenticated()) return router.createUrlTree(['/login']);
    if (!api.profileLoaded()) {
      try { await api.refreshProfile(); } catch { return router.createUrlTree(['/login']); }
    }
    if (!api.hasRoleModule(moduleCode)) {
      return router.createUrlTree([api.firstAllowedRoute()]);
    }
    return true;
  };
}
