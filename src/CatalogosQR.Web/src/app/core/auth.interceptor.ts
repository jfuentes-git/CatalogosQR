import { HttpInterceptorFn } from '@angular/common/http';
import { environment } from '../../environments/environment';
import { tokenKey } from './auth.service';

export const authInterceptor: HttpInterceptorFn = (request, next) => {
  const requestOrigin = new URL(request.url, globalThis.location.origin).origin;
  const apiOrigin = new URL(environment.apiBaseUrl, globalThis.location.origin).origin;
  const token = sessionStorage.getItem(tokenKey) || localStorage.getItem(tokenKey);
  if (requestOrigin !== apiOrigin) return next(request);

  const headers: Record<string, string> = {};
  if (apiOrigin.includes('ngrok')) {
    headers['ngrok-skip-browser-warning'] = 'true';
  }
  if (token) headers['Authorization'] = `Bearer ${token}`;
  if (Object.keys(headers).length === 0) return next(request);

  return next(request.clone({ setHeaders: headers }));
};
