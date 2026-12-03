import { Component, DestroyRef, OnInit, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { EMPTY, catchError, switchMap, timer } from 'rxjs';
import { ApiService } from '../api.service';
import { MatchClock } from '../match-clock';
import { MarketSummary } from '../models';
import { MoneyPipe } from '../money.pipe';

@Component({
  selector: 'app-markets',
  imports: [RouterLink, MoneyPipe, MatchClock],
  template: `
    <h1>Marchés</h1>
    <table class="grid">
      <thead>
        <tr><th>Événement</th><th>Marché</th><th>Temps de jeu</th><th>Statut</th><th class="num">Volume apparié</th></tr>
      </thead>
      <tbody>
        @for (m of markets(); track m.id) {
          <tr>
            <td><a [routerLink]="['/markets', m.id]">{{ m.eventName }}</a></td>
            <td>{{ m.name }}</td>
            <td><app-match-clock [phase]="m.phase" [minute]="m.gameMinute" [home]="m.homeGoals" [away]="m.awayGoals" /></td>
            <td><span class="badge" [class]="m.status.toLowerCase()">{{ m.status }}</span></td>
            <td class="num">{{ m.totalMatched | money }}</td>
          </tr>
        } @empty {
          <tr><td colspan="5">Aucun marché</td></tr>
        }
      </tbody>
    </table>
  `,
})
export class MarketsPage implements OnInit {
  private readonly api = inject(ApiService);
  private readonly destroyRef = inject(DestroyRef);
  protected readonly markets = signal<MarketSummary[]>([]);

  ngOnInit(): void {
    timer(0, 2000)
      .pipe(
        switchMap(() => this.api.getMarkets().pipe(catchError(() => EMPTY))),
        takeUntilDestroyed(this.destroyRef))
      .subscribe(m => this.markets.set(m));
  }
}
