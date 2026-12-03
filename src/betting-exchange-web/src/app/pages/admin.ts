import { Component, DestroyRef, OnInit, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { EMPTY, catchError, forkJoin, of, switchMap, timer } from 'rxjs';
import { ApiService } from '../api.service';
import { MatchClock } from '../match-clock';
import { MarketView } from '../models';
import { SessionService } from '../session.service';

@Component({
  selector: 'app-admin',
  imports: [MatchClock],
  template: `
    <h1>Administration</h1>

    @if (!session.currentUser()?.isAdmin) {
      <p class="msg error">Cette page est réservée aux administrateurs. Déconnectez-vous puis connectez-vous avec le compte « admin ».</p>
    }

    <table class="grid">
      <thead><tr><th>Événement</th><th>Match</th><th>Statut</th><th>Vainqueur</th></tr></thead>
      <tbody>
        @for (m of markets(); track m.id) {
          <tr>
            <td>{{ m.eventName }} <small>{{ m.name }}</small></td>
            <td>
              <app-match-clock [phase]="m.phase" [minute]="m.gameMinute" [home]="m.homeGoals" [away]="m.awayGoals" />
              @if (m.phase === 'NOT_STARTED' && m.status !== 'SETTLED') {
                <button type="button" class="link" (click)="kickoff(m)">Coup d'envoi</button>
              }
            </td>
            <td><span class="badge" [class]="m.status.toLowerCase()">{{ m.status }}</span></td>
            <td>{{ winnerName(m) }}</td>
          </tr>
        }
      </tbody>
    </table>

    <h2>Outils de démo</h2>
    <div class="tools">
      <button type="button" (click)="togglePause()">
        {{ running() ? 'Pause générale (matchs et bots)' : 'Reprendre (matchs et bots en pause)' }}
      </button>
      @if (suspensionsAvailable()) {
        <button type="button" (click)="toggleSuspensions()">
          Suspension des marchés sur but : {{ suspensionsEnabled() ? 'active — désactiver' : 'désactivée — activer' }}
        </button>
      }
      <button type="button" class="danger" (click)="reset()">Réinitialiser la démo</button>
    </div>

    @if (message(); as msg) {
      <p class="msg" [class.error]="msg.error">{{ msg.text }}</p>
    }
  `,
})
export class AdminPage implements OnInit {
  protected readonly session = inject(SessionService);
  private readonly api = inject(ApiService);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly markets = signal<MarketView[]>([]);
  protected readonly message = signal<{ text: string; error: boolean } | null>(null);

  protected readonly botsEnabled = signal(false);
  protected readonly suspensionsEnabled = signal(false);
  // Fonctionnalité présente côté API ? (désactivée dans la configuration pour la démo => masquée)
  protected readonly suspensionsAvailable = signal(false);
  protected readonly clockEnabled = signal(false);

  // En marche dès qu'un des deux tourne ; la pause (ou la reprise) agit sur l'horloge des matchs ET sur les bots
  protected running(): boolean {
    return this.clockEnabled() || this.botsEnabled();
  }

  protected togglePause(): void {
    const enabled = !this.running();
    forkJoin([this.api.setClock(enabled), this.api.setBots(enabled)]).subscribe({
      next: ([clock, bots]) => {
        this.clockEnabled.set(clock.enabled);
        this.botsEnabled.set(bots.enabled);
      },
      error: err => this.showError(err),
    });
  }

  protected kickoff(m: MarketView): void {
    this.api.kickoff(m.eventId).subscribe({
      next: () => this.message.set({ text: `Coup d'envoi : ${m.eventName}`, error: false }),
      error: err => this.showError(err),
    });
  }

  protected toggleSuspensions(): void {
    this.api.setSuspensions(!this.suspensionsEnabled()).subscribe({
      next: s => this.suspensionsEnabled.set(s.enabled),
      error: err => this.showError(err),
    });
  }

  protected reset(): void {
    if (!confirm('Remettre la démo à zéro ? Tous les ordres, paris et soldes seront réinitialisés.')) return;
    this.api.resetDemo().subscribe({
      next: () => {
        this.message.set({ text: 'Démo réinitialisée.', error: false });
        this.session.refresh();
      },
      error: err => this.showError(err),
    });
  }

  private showError(err: { error?: unknown; status?: number }): void {
    this.message.set({
      text: typeof err.error === 'string' && err.error ? err.error : `Erreur ${err.status}`,
      error: true,
    });
  }

  ngOnInit(): void {
    this.api.getBots().subscribe({ next: s => this.botsEnabled.set(s.enabled), error: () => { /* non admin */ } });
    this.api.getClock().subscribe({ next: s => this.clockEnabled.set(s.enabled), error: () => { /* non admin */ } });
    this.api.getSuspensions().subscribe({
      next: s => { this.suspensionsAvailable.set(true); this.suspensionsEnabled.set(s.enabled); },
      error: () => { /* fonctionnalité absente (404) ou non admin : l'interrupteur reste masqué */ },
    });

    timer(0, 3000)
      .pipe(
        switchMap(() => this.api.getMarkets().pipe(
          switchMap(list => list.length
            ? forkJoin(list.map(m => this.api.getMarket(m.id)))
            : of([] as MarketView[])),
          catchError(() => EMPTY))),
        takeUntilDestroyed(this.destroyRef))
      .subscribe(m => this.markets.set(m));
  }

  protected winnerName(m: MarketView): string {
    return m.selections.find(s => s.isWinner)?.name ?? '—';
  }
}
