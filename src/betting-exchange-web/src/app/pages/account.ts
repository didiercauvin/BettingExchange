import { DatePipe } from '@angular/common';
import { Component, DestroyRef, OnInit, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { EMPTY, catchError, merge, switchMap, timer } from 'rxjs';
import { ApiService } from '../api.service';
import { LedgerEntry } from '../models';
import { MoneyPipe } from '../money.pipe';
import { SessionService } from '../session.service';

const TYPE_LABELS: Record<string, string> = {
  DEPOSIT: 'Dépôt',
  SETTLEMENT: 'Règlement',
  COMMISSION: 'Commission',
};

@Component({
  selector: 'app-account',
  imports: [FormsModule, DatePipe, MoneyPipe],
  template: `
    <h1>Mon compte <small>{{ session.currentUser()?.username }}</small></h1>

    @if (session.account(); as acc) {
      <div class="cards">
        <div class="card"><span>Solde</span><strong>{{ acc.balance | money }}</strong></div>
        <div class="card"><span>Exposition</span><strong>{{ acc.exposure | money }}</strong></div>
        <div class="card main"><span>Disponible</span><strong>{{ acc.available | money }}</strong></div>
      </div>
    }

    <section class="panel">
      <h2>Ajouter du cash</h2>
      <p class="hint">Dépôt fictif, sans moyen de paiement : de 1 € à 10 000 € par opération.</p>

      <div class="chips">
        @for (a of quickAmounts; track a) {
          <button type="button" class="chip" [disabled]="busy()" (click)="deposit(a)">+ {{ a }} €</button>
        }
      </div>

      <form class="custom" (ngSubmit)="deposit(amount)">
        <label>Autre montant (€)
          <input name="amount" type="number" min="1" max="10000" step="1" [(ngModel)]="amount">
        </label>
        <button type="submit" class="submit login" [disabled]="!amount || busy()">Ajouter</button>
      </form>

      @if (message(); as msg) {
        <p class="msg" [class.error]="msg.error">{{ msg.text }}</p>
      }
    </section>

    <h2>Historique</h2>
    <table class="grid">
      <thead><tr><th>Date</th><th>Type</th><th>Description</th><th class="num">Montant</th></tr></thead>
      <tbody>
        @for (e of ledger(); track e.id) {
          <tr>
            <td>{{ toDate(e.createdAt) | date: 'dd/MM/yyyy HH:mm:ss' }}</td>
            <td>{{ label(e.type) }}</td>
            <td>{{ e.description }}</td>
            <td class="num" [class.pos]="e.amount > 0" [class.neg]="e.amount < 0">{{ e.amount | money }}</td>
          </tr>
        } @empty {
          <tr><td colspan="4">Aucun mouvement</td></tr>
        }
      </tbody>
    </table>
  `,
})
export class AccountPage implements OnInit {
  protected readonly session = inject(SessionService);
  private readonly api = inject(ApiService);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly quickAmounts = [10, 50, 100, 500];
  protected amount: number | null = null;
  protected readonly ledger = signal<LedgerEntry[]>([]);
  protected readonly busy = signal(false);
  protected readonly message = signal<{ text: string; error: boolean } | null>(null);

  ngOnInit(): void {
    merge(timer(0, 3000), this.session.refresh$)
      .pipe(
        switchMap(() => this.api.getLedger().pipe(catchError(() => EMPTY))),
        takeUntilDestroyed(this.destroyRef))
      .subscribe(l => this.ledger.set(l));
  }

  protected label(type: string): string {
    return TYPE_LABELS[type] ?? type;
  }

  // L'API renvoie des dates UTC sans suffixe "Z"
  protected toDate(value: string): Date {
    return new Date(value.endsWith('Z') ? value : value + 'Z');
  }

  protected deposit(euros: number | null): void {
    if (!euros) return;
    this.busy.set(true);
    this.api.deposit(Math.round(euros * 100)).subscribe({
      next: acc => {
        this.busy.set(false);
        this.amount = null;
        this.session.account.set(acc);
        this.message.set({ text: `${euros} € ajoutés à votre compte.`, error: false });
        this.session.refresh();
      },
      error: err => {
        this.busy.set(false);
        this.message.set({
          text: typeof err.error === 'string' && err.error ? err.error : 'Dépôt impossible',
          error: true,
        });
      },
    });
  }
}
