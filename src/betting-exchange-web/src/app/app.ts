import { Component, DestroyRef, OnInit, inject } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { EMPTY, catchError, merge, switchMap, timer } from 'rxjs';
import { ApiService } from './api.service';
import { MoneyPipe } from './money.pipe';
import { SessionService } from './session.service';

@Component({
  imports: [RouterOutlet, RouterLink, RouterLinkActive, MoneyPipe],
  selector: 'app-root',
  templateUrl: './app.html',
})
export class App implements OnInit {
  protected readonly session = inject(SessionService);
  private readonly api = inject(ApiService);
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);

  ngOnInit(): void {
    // Polling du compte toutes les 2 s (+ rafraîchissement à la demande)
    // TODO(refacto) : polling HTTP, à remplacer par du push temps réel
    merge(timer(0, 2000), this.session.refresh$)
      .pipe(
        switchMap(() =>
          this.session.userId()
            ? this.api.getAccount().pipe(
                catchError(err => {
                  // Compte disparu (ex. reset de la démo) : retour à l'écran de connexion
                  if (err.status === 404) this.logout();
                  return EMPTY;
                }))
            : EMPTY),
        takeUntilDestroyed(this.destroyRef))
      .subscribe(account => this.session.account.set(account));
  }

  protected logout(): void {
    this.session.logout();
    this.router.navigateByUrl('/login');
  }
}
