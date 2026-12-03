import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { Account, CashOutOption, CashOutResult, LedgerEntry, LoginResponse, MarketCashOutResult, MarketSummary, MarketView, Order, PlaceOrderRequest, Position, User } from './models';

// URL relative : le proxy de dev (proxy.conf.js) route /api vers l'API .NET
// TODO(refacto) : un seul service qui fait tous les appels HTTP
const API = '/api';

@Injectable({ providedIn: 'root' })
export class ApiService {
  private http = inject(HttpClient);

  getUsers(): Observable<User[]> {
    return this.http.get<User[]>(`${API}/users`);
  }

  login(username: string): Observable<LoginResponse> {
    return this.http.post<LoginResponse>(`${API}/auth/login`, { username });
  }

  getAccount(): Observable<Account> {
    return this.http.get<Account>(`${API}/account`);
  }

  getLedger(): Observable<LedgerEntry[]> {
    return this.http.get<LedgerEntry[]>(`${API}/account/ledger`);
  }

  deposit(amountCents: number): Observable<Account> {
    return this.http.post<Account>(`${API}/account/deposit`, { amount: amountCents });
  }

  getMarkets(): Observable<MarketSummary[]> {
    return this.http.get<MarketSummary[]>(`${API}/markets`);
  }

  getMarket(id: number): Observable<MarketView> {
    return this.http.get<MarketView>(`${API}/markets/${id}`);
  }

  getPosition(marketId: number): Observable<Position[]> {
    return this.http.get<Position[]>(`${API}/markets/${marketId}/position`);
  }

  getOrders(marketId: number): Observable<Order[]> {
    return this.http.get<Order[]>(`${API}/orders`, { params: { marketId } });
  }

  getCashOut(marketId: number): Observable<CashOutOption[]> {
    return this.http.get<CashOutOption[]>(`${API}/markets/${marketId}/cashout`);
  }

  // Bouton « Cash Out » du marché : sort de toutes les sélections où l'on a une position
  cashOutMarket(marketId: number): Observable<MarketCashOutResult> {
    return this.http.post<MarketCashOutResult>(`${API}/markets/${marketId}/cashout`, {});
  }

  cashOut(selectionId: number, percent: number): Observable<CashOutResult> {
    return this.http.post<CashOutResult>(`${API}/orders/cashout`, { selectionId, percent });
  }

  placeOrder(request: PlaceOrderRequest): Observable<Order> {
    return this.http.post<Order>(`${API}/orders`, request);
  }

  cancelOrder(id: number): Observable<Order> {
    return this.http.delete<Order>(`${API}/orders/${id}`);
  }

  getBots(): Observable<{ enabled: boolean }> {
    return this.http.get<{ enabled: boolean }>(`${API}/admin/bots`);
  }

  setBots(enabled: boolean): Observable<{ enabled: boolean }> {
    return this.http.post<{ enabled: boolean }>(`${API}/admin/bots`, { enabled });
  }

  getSuspensions(): Observable<{ enabled: boolean }> {
    return this.http.get<{ enabled: boolean }>(`${API}/admin/suspensions`);
  }

  setSuspensions(enabled: boolean): Observable<{ enabled: boolean }> {
    return this.http.post<{ enabled: boolean }>(`${API}/admin/suspensions`, { enabled });
  }

  getClock(): Observable<{ enabled: boolean }> {
    return this.http.get<{ enabled: boolean }>(`${API}/admin/clock`);
  }

  setClock(enabled: boolean): Observable<{ enabled: boolean }> {
    return this.http.post<{ enabled: boolean }>(`${API}/admin/clock`, { enabled });
  }

  kickoff(eventId: number): Observable<void> {
    return this.http.post<void>(`${API}/admin/events/${eventId}/kickoff`, {});
  }

  resetDemo(): Observable<void> {
    return this.http.post<void>(`${API}/admin/reset`, {});
  }

  settleMarket(marketId: number, winnerSelectionId: number): Observable<void> {
    return this.http.post<void>(`${API}/admin/markets/${marketId}/settle`, { winnerSelectionId });
  }
}
