// Miroir des modèles de l'API (montants en centimes)

export interface User {
  id: number;
  username: string;
  isAdmin: boolean;
  isBot: boolean;
}

export interface LoginResponse extends User {
  created: boolean;
}

export interface Account {
  userId: number;
  username: string;
  balance: number;
  exposure: number;
  available: number;
}

export interface LedgerEntry {
  id: number;
  userId: number;
  type: string;
  amount: number;
  marketId: number | null;
  description: string | null;
  createdAt: string;
}

export interface PriceLevel {
  price: number;
  size: number;
}

export interface SelectionView {
  id: number;
  name: string;
  isWinner: boolean | null;
  back: PriceLevel[];
  lay: PriceLevel[];
}

export interface MarketSummary {
  id: number;
  eventId: number;
  eventName: string;
  startTime: string;
  name: string;
  status: string;
  totalMatched: number;
  phase: string;       // NOT_STARTED / FIRST_HALF / HALF_TIME / SECOND_HALF / FINISHED
  gameMinute: number;  // temps de jeu simulé
  homeGoals: number;
  awayGoals: number;
}

export interface MarketView {
  id: number;
  eventId: number;
  phase: string;
  gameMinute: number;
  homeGoals: number;
  awayGoals: number;
  commissionPercent: number;   // prélevée sur les gains
  eventName: string;
  startTime: string;
  name: string;
  status: string;
  selections: SelectionView[];
}

export interface Order {
  id: number;
  userId: number;
  marketId: number;
  selectionId: number;
  side: string;
  price: number;
  size: number;
  sizeMatched: number;
  status: string;
  createdAt: string;
}

export interface PlaceOrderRequest {
  selectionId: number;
  side: string;
  price: number;
  size: number;
}

// Possibilité de sortir (cash-out) de la position sur une sélection
export interface CashOutOption {
  selectionId: number;
  selectionName: string;
  hasPosition: boolean;
  winResult: number;    // résultat brut des paris sur cette sélection si elle gagne (calcul de sortie)
  loseResult: number;   // idem si elle ne gagne pas
  canExit: boolean;
  reason: string | null;
  side: 'BACK' | 'LAY' | null;
  price: number;
  fullSize: number;     // mise qui égalise exactement le résultat
  maxSize: number;      // liquidité disponible au meilleur prix
  size: number;         // min(fullSize, maxSize)
  levels: { price: number; size: number }[];   // carnet en face, meilleur niveau d'abord
}

export interface MarketCashOutResult {
  orders: CashOutResult[];
  errors: string[];
  message: string;
}

export interface CashOutResult {
  orderId: number;
  side: string;
  price: number;
  matched: number;
  message: string;
}

export interface Position {
  selectionId: number;
  selectionName: string;
  profitIfWins: number;      // avant commission
  profitIfWinsNet: number;   // après commission
}
