import { Injectable, computed, signal } from '@angular/core';
import { Subject } from 'rxjs';
import { Account, User } from './models';

const STORAGE_KEY = 'betting-exchange.user';

// État de la session : utilisateur connecté et compte.
// Stocké dans sessionStorage : chaque onglet a sa propre session (deux utilisateurs côte à côte en démo).
// Pas de dépendance à ApiService (évite un cycle avec l'intercepteur).
@Injectable({ providedIn: 'root' })
export class SessionService {
  readonly currentUser = signal<User | null>(this.load());
  readonly userId = computed(() => this.currentUser()?.id ?? null);
  readonly account = signal<Account | null>(null);

  // Les composants s'abonnent pour recharger leurs données immédiatement
  readonly refresh$ = new Subject<void>();

  login(user: User): void {
    this.currentUser.set(user);
    this.account.set(null);
    try { sessionStorage.setItem(STORAGE_KEY, JSON.stringify(user)); } catch { /* ignore */ }
    this.refresh$.next();
  }

  logout(): void {
    this.currentUser.set(null);
    this.account.set(null);
    try { sessionStorage.removeItem(STORAGE_KEY); } catch { /* ignore */ }
  }

  refresh(): void {
    this.refresh$.next();
  }

  private load(): User | null {
    try {
      const raw = sessionStorage.getItem(STORAGE_KEY);
      return raw ? (JSON.parse(raw) as User) : null;
    } catch {
      return null;
    }
  }
}
