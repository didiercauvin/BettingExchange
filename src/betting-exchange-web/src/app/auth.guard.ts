import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { SessionService } from './session.service';

// Redirige vers /login si personne n'est connecté
export const authGuard: CanActivateFn = (_route, state) => {
  if (inject(SessionService).userId()) return true;
  return inject(Router).createUrlTree(['/login'], { queryParams: { returnUrl: state.url } });
};
