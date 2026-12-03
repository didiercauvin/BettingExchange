import { Component, DestroyRef, OnInit, inject, input, numberAttribute, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { EMPTY, catchError, forkJoin, merge, of, switchMap, timer } from 'rxjs';
import { ApiService } from '../api.service';
import { MatchClock } from '../match-clock';
import { CashOutOption, MarketView, Order, PriceLevel, Position, SelectionView } from '../models';
import { MoneyPipe } from '../money.pipe';
import { SessionService } from '../session.service';

@Component({
  selector: 'app-market-detail',
  imports: [FormsModule, RouterLink, MoneyPipe, MatchClock],
  templateUrl: './market-detail.html',
})
export class MarketDetailPage implements OnInit {
  // Paramètre de route /markets/:id (withComponentInputBinding)
  readonly id = input.required({ transform: numberAttribute });

  private readonly api = inject(ApiService);
  private readonly session = inject(SessionService);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly market = signal<MarketView | null>(null);
  protected readonly orders = signal<Order[]>([]);
  protected readonly positions = signal<Position[]>([]);
  protected readonly cashOuts = signal<CashOutOption[]>([]);

  // Sortie de pari : part de la position à sortir, par sélection (100 % par défaut)
  protected readonly exitPercents = signal<Record<number, number>>({});
  protected readonly exitPercentChoices = [25, 50, 75, 100];
  protected readonly exitBusy = signal(false);
  protected readonly cashOutConfirm = signal(false);
  protected readonly cashOutHover = signal(false);   // survol du bouton : aperçu des résultats après cash out
  protected readonly exitMessage = signal<{ text: string; error: boolean } | null>(null);

  // Ticket de pari
  protected selectionId: number | null = null;
  protected side: 'BACK' | 'LAY' = 'BACK';
  protected price: number | null = null;
  protected stake: number | null = 10;   // en euros
  protected readonly message = signal<{ text: string; error: boolean } | null>(null);

  ngOnInit(): void {
    // TODO(refacto) : polling toutes les 2 s, 3 requêtes à chaque tick
    merge(timer(0, 2000), this.session.refresh$)
      .pipe(
        switchMap(() =>
          forkJoin({
            market: this.api.getMarket(this.id()),
            orders: this.api.getOrders(this.id()).pipe(catchError(() => of([] as Order[]))),
            positions: this.api.getPosition(this.id()).pipe(catchError(() => of([] as Position[]))),
            cashOuts: this.api.getCashOut(this.id()).pipe(catchError(() => of([] as CashOutOption[]))),
          }).pipe(catchError(() => EMPTY))),
        takeUntilDestroyed(this.destroyRef))
      .subscribe(r => {
        this.market.set(r.market);
        this.orders.set(r.orders);
        this.positions.set(r.positions);
        this.cashOuts.set(r.cashOuts);
      });
  }

  // Sélections sur lesquelles le joueur a une position appariée
  protected exitRows(): CashOutOption[] {
    return this.cashOuts().filter(o => o.hasPosition);
  }

  protected exitPercent(o: CashOutOption): number {
    return this.exitPercents()[o.selectionId] ?? 100;
  }

  protected setExitPercent(o: CashOutOption, percent: number): void {
    this.exitPercents.update(p => ({ ...p, [o.selectionId]: percent }));
  }

  // Aperçu de la sortie pour le pourcentage choisi (mêmes formules que le serveur), APRÈS commission.
  // Un LAY de sortie perd sa responsabilité si la sélection gagne et gagne la mise sinon ; un BACK de sortie fait l'inverse.
  protected exitPreview(o: CashOutOption): { size: number; win: number; lose: number; varies: boolean; partial: boolean } {
    const wanted = Math.round(o.fullSize * this.exitPercent(o) / 100);
    const size = Math.min(wanted, o.maxSize);
    const gain = Math.round(size * (o.price - 1));
    const lay = o.side === 'LAY';
    const r = this.results(o.selectionId, lay ? -gain : gain, lay ? size : -size);
    return { size, ...r, partial: size < wanted };
  }

  // Bouton « Cash Out » du marché (comme sur Betfair) : sortie à 100 % de chaque sélection où l'on a une position.
  // Les positions étant additives, le résultat est ensuite identique quelle que soit l'issue.
  // Le montant affiché est le résultat APRÈS commission ; le pire cas si la sortie n'est que partielle.
  protected marketCashOut(): {
    show: boolean; canExit: boolean; reason: string | null; result: number; cashOut: number; exact: boolean;
    orders: { text: string }[]; after: Map<number, number>;
  } {
    const rows = this.exitRows();
    if (rows.length === 0) return { show: false, canExit: false, reason: null, result: 0, cashOut: 0, exact: false, orders: [], after: new Map() };

    const exits = rows.filter(o => o.canExit);
    if (exits.length === 0) {
      const reasons = [...new Set(rows.map(o => o.reason).filter((r): r is string => !!r))];
      return { show: true, canExit: false, reason: reasons.join(' · ') || null, result: 0, cashOut: 0, exact: false, orders: [], after: new Map() };
    }

    // Résultat brut de chaque issue après toutes les sorties
    const gross = new Map<number, number>(this.positions().map(p => [p.selectionId, p.profitIfWins]));
    // Fonds immobilisés avant sortie = pire perte possible (comme la mise d'un Back ou la responsabilité d'un Lay)
    const locked = Math.max(0, -Math.min(...[...gross.values()].map(v => this.net(v))));
    const orders: { text: string }[] = [];
    let exact = true;
    for (const o of exits) {
      // Parcours du carnet niveau par niveau (comme le serveur) : on recalcule le besoin restant à chaque niveau
      let w = o.winResult, l = o.loseResult;
      const lay = o.side === 'LAY';
      for (const level of o.levels) {
        if (Math.abs(w - l) <= 2) break;
        const need = Math.round(Math.abs(w - l) / level.price);
        const size = Math.min(need, level.size);
        if (size < 100) break;
        const gain = Math.round(size * (level.price - 1));
        for (const [selectionId, value] of gross) {
          const onSelection = selectionId === o.selectionId;
          gross.set(selectionId, value + (onSelection ? (lay ? -gain : gain) : (lay ? size : -size)));
        }
        if (lay) { w -= gain; l += size; } else { w += gain; l -= size; }
        orders.push({ text: `${lay ? 'Lay' : 'Back'} ${(size / 100).toFixed(2)} € à ${level.price.toFixed(2)} sur ${o.selectionName}` });
      }
      if (Math.abs(w - l) > 2) exact = false;
    }

    // Une sélection avec position mais impossible à sortir (hors « déjà équilibrée ») rend la sortie partielle
    if (rows.some(o => !o.canExit && o.reason !== 'Position déjà équilibrée')) exact = false;

    const nets = [...gross.values()].map(v => this.net(v));
    const result = Math.min(...nets);
    if (Math.max(...nets) - result > 2) exact = false;
    // Montant du cash out = fonds immobilisés récupérés + profit (comme sur Betfair)
    return { show: true, canExit: true, reason: null, result, cashOut: locked + result, exact, orders,
      after: new Map([...gross].map(([id, v]) => [id, this.net(v)])) };
  }

  // Aperçu du cash out : résultat de chaque sélection après la sortie (affiché sur les lignes du carnet)
  protected cashOutAfter(selectionId: number): number | null {
    if (!this.cashOutConfirm() && !this.cashOutHover()) return null;
    const co = this.marketCashOut();
    return co.canExit ? (co.after.get(selectionId) ?? null) : null;
  }

  protected toggleCashOutConfirm(): void {
    this.cashOutConfirm.update(v => !v);
  }

  protected confirmCashOut(): void {
    this.exitBusy.set(true);
    this.exitMessage.set(null);
    this.api.cashOutMarket(this.id()).subscribe({
      next: r => {
        this.exitBusy.set(false);
        this.cashOutConfirm.set(false);
        this.exitMessage.set({
          text: r.errors.length ? `${r.message} ${r.errors.join(' · ')}` : r.message,
          error: r.errors.length > 0,
        });
        this.session.refresh();
      },
      error: err => {
        this.exitBusy.set(false);
        this.cashOutConfirm.set(false);
        this.exitMessage.set({ text: this.errorText(err), error: true });
        this.session.refresh();
      },
    });
  }

  // Résultat égalisé (à quelques centimes d'arrondi près : chaque pari arrondit sa commission)
  protected balanced(win: number, lose: number): boolean {
    return Math.abs(win - lose) <= 2;
  }

  protected exit(o: CashOutOption): void {
    this.exitBusy.set(true);
    this.exitMessage.set(null);
    this.api.cashOut(o.selectionId, this.exitPercent(o)).subscribe({
      next: r => {
        this.exitBusy.set(false);
        this.exitMessage.set({ text: r.message, error: false });
        this.session.refresh();
      },
      error: err => {
        this.exitBusy.set(false);
        this.exitMessage.set({ text: this.errorText(err), error: true });
        this.session.refresh();
      },
    });
  }

  // Colonnes Back : du moins bon au meilleur prix (le meilleur est collé au centre)
  protected backCells(s: SelectionView): (PriceLevel | undefined)[] {
    return [s.back[2], s.back[1], s.back[0]];
  }

  // Colonnes Lay : du meilleur au moins bon
  protected layCells(s: SelectionView): (PriceLevel | undefined)[] {
    return [s.lay[0], s.lay[1], s.lay[2]];
  }

  protected pick(s: SelectionView, side: 'BACK' | 'LAY', level: PriceLevel | undefined): void {
    if (!level) return;
    this.selectionId = s.id;
    this.side = side;
    this.price = level.price;
    this.message.set(null);
  }

  protected selectionName(id: number): string {
    return this.market()?.selections.find(s => s.id === id)?.name ?? String(id);
  }

  // Résultat si la sélection gagne, APRÈS commission
  protected profitIfWins(selectionId: number): number {
    return this.positions().find(p => p.selectionId === selectionId)?.profitIfWinsNet ?? 0;
  }

  // Commission prélevée sur un gain (centimes) : même calcul que le serveur
  protected commission(gainCents: number): number {
    return Math.round(gainCents * (this.market()?.commissionPercent ?? 0) / 100);
  }

  // Résultat APRÈS commission d'une issue : la commission porte sur le résultat net du marché,
  // seulement s'il est positif. Une perte n'est jamais commissionnée.
  protected net(grossCents: number): number {
    return grossCents - (grossCents > 0 ? this.commission(grossCents) : 0);
  }

  private grossIfWins(selectionId: number): number {
    return this.positions().find(p => p.selectionId === selectionId)?.profitIfWins ?? 0;
  }

  // Résultats nets de la position pour une sélection : si elle gagne, et sinon (au pire des autres issues).
  // onSelection / onOthers = variation brute éventuelle apportée par un pari à venir (ticket, sortie).
  protected results(selectionId: number, onSelection = 0, onOthers = 0): { win: number; lose: number; varies: boolean } {
    const win = this.net(this.grossIfWins(selectionId) + onSelection);
    const others = this.positions()
      .filter(p => p.selectionId !== selectionId)
      .map(p => this.net(p.profitIfWins + onOthers));
    const lose = others.length ? Math.min(...others) : 0;
    const varies = others.length > 0 && Math.max(...others) !== lose;
    return { win, lose, varies };
  }

  // Perte maximale (= montant bloqué) : BACK = la mise, LAY = mise × (cote − 1)
  protected get liabilityCents(): number {
    if (!this.price || !this.stake) return 0;
    const stakeCents = Math.round(this.stake * 100);
    return this.side === 'BACK' ? stakeCents : Math.round(stakeCents * (this.price - 1));
  }

  // Gain potentiel APRÈS commission : BACK = mise × (cote − 1), LAY = la mise de l'adversaire, moins la commission
  protected get profitCents(): number {
    if (!this.price || !this.stake) return 0;
    const stakeCents = Math.round(this.stake * 100);
    const gross = this.side === 'BACK' ? Math.round(stakeCents * (this.price - 1)) : stakeCents;
    return gross - this.commission(gross);
  }

  // Résultat du joueur si `selectionId` gagne, APRÈS le pari en cours de saisie dans le ticket
  // (null s'il n'y a pas de pari valide en cours de saisie).
  // Variation BRUTE apportée au résultat d'une issue par le pari en cours de saisie :
  //  - sélection du ticket qui gagne : BACK = +gain, LAY = -responsabilité
  //  - toute autre sélection qui gagne (donc celle du ticket perd) : BACK = -mise, LAY = +mise
  // Puis la commission est appliquée sur le résultat net de l'issue (jamais sur une perte).
  protected projected(selectionId: number): number | null {
    if (!this.selectionId || !this.price || !this.stake) return null;
    const stakeCents = Math.round(this.stake * 100);
    const gainCents = Math.round(stakeCents * (this.price - 1));
    const delta = selectionId === this.selectionId
      ? (this.side === 'BACK' ? gainCents : -this.liabilityCents)
      : (this.side === 'BACK' ? -stakeCents : stakeCents);
    return this.net(this.grossIfWins(selectionId) + delta);
  }

  protected get canSubmit(): boolean {
    return !!this.selectionId && !!this.price && !!this.stake && this.market()?.status === 'OPEN';
  }

  protected submit(): void {
    if (!this.canSubmit) return;
    this.api.placeOrder({
      selectionId: this.selectionId!,
      side: this.side,
      price: this.price!,
      size: Math.round(this.stake! * 100),
    }).subscribe({
      next: order => {
        const matched = order.sizeMatched / 100;
        this.message.set({ text: `Ordre #${order.id} : ${order.status} (apparié ${matched.toFixed(2)} €)`, error: false });
        // Ticket vidé : sinon l'aperçu sous les sélections s'ajoute à la position déjà prise
        this.selectionId = null;
        this.price = null;
        this.stake = 10;
        this.session.refresh();
      },
      error: err => this.message.set({ text: this.errorText(err), error: true }),
    });
  }

  protected cancel(order: Order): void {
    this.api.cancelOrder(order.id).subscribe({
      next: () => this.session.refresh(),
      error: err => this.message.set({ text: this.errorText(err), error: true }),
    });
  }

  private errorText(err: { error?: unknown; message?: string }): string {
    return typeof err.error === 'string' && err.error ? err.error : (err.message ?? 'Erreur');
  }
}
