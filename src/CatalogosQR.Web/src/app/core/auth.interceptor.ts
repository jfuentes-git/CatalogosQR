import { HttpInterceptorFn } from '@angular/common/http';
import { environment } from '../../environments/environment';
import { tokenKey } from './auth.service';

export const authInterceptor: HttpInterceptorFn = (request, next) => {
  const requestOrigin = new URL(request.url, globalThis.location.origin).origin;
  const apiOrigin = new URL(environment.apiBaseUrl, globalThis.location.origin).origin;
  const token = sessionStorage.getItem(tokenKey);
  if (requestOrigin !== apiOrigin) return next(request);

  const headers: Record<string, string> = {
    // Ngrok Free muestra una página intersticial a solicitudes de navegador.
    // Este encabezado permite que la API reciba directamente la solicitud.
    'ngrok-skip-browser-warning': 'true'
  };
  if (token) headers['Authorization'] = `Bearer ${token}`;

  return next(request.clone({ setHeaders: headers }));
};
