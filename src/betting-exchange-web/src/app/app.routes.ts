import { Routes } from '@angular/router';
import { AccountPage } from './pages/account';
import { AdminPage } from './pages/admin';
import { LoginPage } from './pages/login';
import { MarketDetailPage } from './pages/market-detail';
import { MarketsPage } from './pages/markets';
import { authGuard } from './auth.guard';

export const routes: Routes = [
  { path: '', redirectTo: 'markets', pathMatch: 'full' },
  { path: 'login', component: LoginPage },
  { path: 'markets', component: MarketsPage, canActivate: [authGuard] },
  { path: 'markets/:id', component: MarketDetailPage, canActivate: [authGuard] },
  { path: 'account', component: AccountPage, canActivate: [authGuard] },
  { path: 'admin', component: AdminPage, canActivate: [authGuard] },
  { path: '**', redirectTo: 'markets' },
];
