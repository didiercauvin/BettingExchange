import { HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { SessionService } from './session.service';

// Ajoute l'en-tête X-User-Id attendu par l'API
export const userInterceptor: HttpInterceptorFn = (req, next) => {
  const id = inject(SessionService).userId();
  return next(id ? req.clone({ setHeaders: { 'X-User-Id': String(id) } }) : req);
};
