# Backlog de refactoring

La v1 est volontairement « à l'ancienne » (Controller → Service → DAL). Ce document recense les dettes laissées
**exprès**, le pattern ou la bonne pratique qui les corrige, et l'ordre conseillé pour en faire des démos.
Les repères `// TODO(refacto)` dans le code correspondent aux entrées marquées « TODO ».

Lecture rapide : **filet de sécurité d'abord** (tests), puis du plus localisé au plus structurant.

---

## 0. Prérequis : le filet de sécurité

| Quoi | Pourquoi |
|---|---|
| **Tests d'intégration sur l'API** (base jetable) | Les scénarios chiffrés de la session sont prêts : appariement partiel, exécution au meilleur prix, exposition compensée, commission seulement sur le net positif, Cash Out multi-niveaux, règlement. Sans eux, chaque refactoring est un pari. |
| **Tests unitaires sur les calculs purs** | `Liability`, `Commission`, `RecalcExposure` (netting), `MatchModel.Probabilities`, formule de Cash Out. Ces calculs doivent d'abord sortir de leur contexte (voir 3 et 4). |

**Démo : « Refactorer en sécurité »** : écrire 5 tests de caractérisation, puis les relancer après chaque étape.

---

## 1. Chaînes magiques et types faibles — *facile, très visuel*

| Dette | Où |
|---|---|
| `"BACK"`, `"LAY"`, `"OPEN"`, `"MATCHED"`, `"CANCELLED"`, `"SETTLED"`, `"SUSPENDED"`, `"FIRST_HALF"`… écrites partout comme chaînes | Services, DAL, front (`models.ts`, templates) |
| Montants en `long` sans type : centimes et euros se mélangent | `Size`, `Balance`, `Exposure`, `ProfitIfWins` |
| Cotes en `decimal` brut : les bornes (1,01 à 1000, 2 décimales) sont vérifiées à la main dans la méthode | `OrderService.PlaceOrder` |

**Patterns** : enums (`Side`, `OrderStatus`, `MarketStatus`, `Phase`), value objects (`Money`, `Odds`), constantes partagées avec le front (génération de types).
**Gain montrable** : une faute de frappe sur un statut compile aujourd'hui et plante en production.

## 2. Pas de DTO — *facile, effet immédiat*

| Dette | Où |
|---|---|
| Les modèles de base (`DbModels`) servent aussi de contrat d'API ; `ApiModels` mélange vues, requêtes et résultats | `Models/` |
| Pas de validation déclarative des entrées (`PlaceOrderRequest`…) | Contrôleurs / `OrderService` |

**Patterns** : DTO de requête/réponse séparés du modèle de persistance, validation (FluentValidation ou attributs), mapping explicite.

## 3. Duplication des règles de calcul — *moyen, pédagogique*

| Dette | Où |
|---|---|
| **Résultat par issue / commission / Cash Out calculés deux fois** : serveur (`MarketService`, `SettlementService`, `CashOutService`) **et** client (`market-detail.ts`) | Back + front |
| Règle d'exposition calculée **dans la DAL** (`RecalcExposure`) — TODO | `AccountDal.cs:40` |
| Règle de commission répartie entre `OrderService`, `SettlementService`, `MarketService` | Services |

**Patterns** : **domaine riche** (agrégat `Position` / `Market` avec ses calculs purs), le serveur calcule et le client affiche (endpoint « aperçu Cash Out »), DAL réduite à la persistance.
**Gain montrable** : un seul endroit à modifier quand la commission change.

## 4. Méthode d'appariement trop longue — *moyen*

| Dette | Où |
|---|---|
| `PlaceOrder` mélange validation, règles métier, matching, persistance, calcul d'exposition — TODO | `OrderService.cs:41` |
| Appariement, exécution au prix de l'ordre en attente et auto-appariement dans la même boucle | idem |

**Patterns** : extraction en moteur d'appariement pur (`MatchingEngine` sans accès base), `Specification`/règles de validation, ou **CQRS** léger (commande `PlaceOrder` / requêtes de lecture).
**Gain montrable** : le moteur devient testable en mémoire, sans base.

## 5. Concurrence : le verrou global — *structurant*

| Dette | Où |
|---|---|
| `MatchingLock` statique : tout l'appariement est sérialisé, tous marchés confondus — TODO | `OrderService.cs:8` |
| Le Cash Out, les bots et la suspension passent tous par ce même verrou | `CashOutService`, `BotService`, `MarketSuspensionService` |

**Patterns** : verrou **par marché**, puis file d'ordres par marché (un « acteur » par marché, `Channel<T>`), transactions explicites et niveau d'isolation, concurrence optimiste (version/rowversion).
**Gain montrable** : deux marchés s'apparient en parallèle, mesurés par un test de charge.

## 6. Atomicité du Cash Out — *structurant, lié au 5*

| Dette | Où |
|---|---|
| Sorties enchaînées ordre par ordre ; si la liquidité disparaît en cours de route, le Cash Out est partiel — TODO ×2 | `CashOutService.cs:15` et `:95` |
| Les ordres en attente sont annulés **avant** la sortie, même si celle-ci échoue ensuite | `CashOutMarket` |
| Calcul de sortie et exécution séparés (la liquidité lue peut avoir bougé) | idem |

**Patterns** : **unité de travail** (une transaction pour tout le Cash Out), calcul et exécution dans la même section verrouillée, **saga/compensation** si on sépare les étapes.

## 7. Authentification — *simple à illustrer*

| Dette | Où |
|---|---|
| « Auth » par simple en-tête `X-User-Id`, sans jeton ni session — TODO | `AuthService.cs:8` |
| Contrôle d'autorisation copié-collé dans les contrôleurs — TODO ×2 | `AdminController.cs:126`, `MarketsController.cs:35` |

**Patterns** : JWT ou cookie d'authentification, `[Authorize]` + politiques (`AdminOnly`), `IHttpContextAccessor` / `ClaimsPrincipal`, filtre ou middleware.

## 8. Accès aux données — *moyen*

| Dette | Où |
|---|---|
| **N+1 requêtes** (2 par sélection) pour construire le carnet — TODO | `MarketService.cs:26` |
| Connexions ouvertes à chaque appel, transactions manuelles passées d'une méthode à l'autre | `BaseDal`, DAL |
| Pas de migrations versionnées : scripts `01`–`04` à rejouer à la main | `db/` |
| Le script de réinitialisation embarqué contient `USE BettingExchange` en dur : inutilisable sur une autre base | `02-seed.sql` / `ResetService` |

**Patterns** : requêtes agrégées (un seul `GROUP BY`), Unit of Work + Repository (ou EF Core), outil de migrations (DbUp / FluentMigrator / EF).

## 9. Services de fond — *moyen*

| Dette | Où |
|---|---|
| `BotService` : logique de cotation et accès DAL mélangés ; passe par `OrderService` — TODO | `BotService.cs:15` |
| `MatchClockService` : horloge, buts, règlement et fin de match dans la même classe ; états en mémoire dans un singleton | `MatchClockService.cs` |
| Communication entre services par état partagé (`SuspensionState.Goals`, `BotState`…) plutôt que par événements | `Program.cs` |
| Configuration lue par clés magiques (`Config.GetValue("MatchClock:…")`) répétées | services |

**Patterns** : **événements de domaine** (`GoalScored`, `MatchFinished`) + bus en mémoire (MediatR ou `Channel`), `IOptions<T>` fortement typé, séparation modèle de match / orchestration.
**Gain montrable** : « but marqué » déclenche suspension + recotation des bots sans que les services se connaissent.

## 10. Front Angular — *plus indépendant*

| Dette | Où |
|---|---|
| **Un seul `ApiService`** pour tous les appels — TODO | `api.service.ts:7` |
| **Polling HTTP** (compte, marché, ordres, admin) — TODO ×2 | `app.ts:22`, `market-detail.ts:46` (3 requêtes toutes les 2 s) |
| Composant `market-detail` énorme : état, calculs, formulaire, Cash Out, rendu | `market-detail.ts` |
| Code mort du Cash Out partiel par sélection (`exit`, pourcentages) et de `settle` | `market-detail.ts`, `ApiService`, API |

**Patterns** : services par domaine (`MarketsApi`, `OrdersApi`…), **SignalR / SSE** pour le push, découpage en composants (`ladder`, `ticket`, `cashout-button`, `orders-table`), store à base de signals, logique de calcul sortie du composant.

---

## Ordre conseillé pour les démos

| # | Étape | Durée | Risque | Dépend de |
|---|---|---|---|---|
| 1 | Tests de caractérisation (0) | — | faible | — |
| 2 | Enums / value objects (1) | court | faible | 1 |
| 3 | DTO + validation (2) | court | faible | 1 |
| 4 | Extraire les calculs purs (3) | moyen | moyen | 1 |
| 5 | Découper `PlaceOrder` / moteur d'appariement (4) | moyen | moyen | 1, 4 |
| 6 | Auth + autorisation (7) | court | faible | — |
| 7 | Accès aux données : N+1, migrations (8) | moyen | moyen | 1 |
| 8 | Verrou par marché → file par marché (5) | long | élevé | 5 |
| 9 | Cash Out atomique (6) | moyen | élevé | 5, 8 |
| 10 | Événements de domaine pour bots / horloge / suspension (9) | moyen | moyen | 5 |
| 11 | Front : découpage + push temps réel (10) | long | moyen | 3 |

**Idées de fils rouges** : (a) « de la méthode de 150 lignes à un moteur testable » (étapes 4 → 5), (b) « passer à l'échelle » (étapes 8 → 9), (c) « un seul endroit pour la règle de commission » (étape 4).

## Dettes volontairement **non** corrigées dans la v1 (à ne pas perdre)

- Pas de comptabilité en partie double (un journal par joueur) : à traiter avec l'étape 4.
- Montants affichés calculés par le client : voir étape 4.
- Pas de gestion des matchs annulés (void), d'autres marchés, ni de délai en jeu : fonctionnalités, pas refactoring (voir `formation-betting-exchange.md`).
