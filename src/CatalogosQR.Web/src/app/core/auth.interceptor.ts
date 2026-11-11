import { HttpInterceptorFn } from '@angular/common/http';
import { environment } from '../../environments/environment';
import { tokenKey } from './auth.service';

export const authInterceptor: HttpInterceptorFn = (request, next) => {
  const requestOrigin = new URL(request.url, globalThis.location.origin).origin;
  const apiOrigin = new URL(environment.apiBaseUrl, globalThis.location.origin).origin;
  const token = sessionStorage.getItem(tokenKey);
  return next(token && requestOrigin === apiOrigin ? request.clone({ setHeaders: { Authorization: `Bearer ${token}` } }) : request);
};
