# Architecture – Betting Exchange

## Vue d'ensemble

```mermaid
flowchart TB
    subgraph Aspire["AppHost .NET Aspire (dashboard :15510) + ServiceDefaults (/health, /alive)"]
        direction TB

        subgraph Web["Front Angular :4210"]
            Pages["pages: login, markets, market-detail, account, admin"]
            Core["api.service, session.service, user.interceptor, auth.guard, match-clock"]
            Pages --> Core
        end

        subgraph Api["API ASP.NET Core :5031"]
            direction TB
            Ctrl["Controllers<br/>Auth, Account, Markets, Orders, CashOut, Users, Admin"]
            Svc["Services<br/>Auth, Account, Market, Order (matching), CashOut, Settlement, Reset"]
            Dal["DAL (SQL direct, BaseDal)<br/>User, Account, Market, Order, Match, Ledger, Admin"]
            Ctrl --> Svc --> Dal

            subgraph Bg["Tâches de fond (BackgroundService)"]
                Bot["BotService<br/>liquidité"]
                Clock["MatchClockService<br/>horloge, buts (MatchModel), règlement à 90'"]
                Susp["MarketSuspensionService<br/>suspension 8 s sur but"]
            end
            Bg --> Svc
        end

        Core -- "/api (proxy.conf.js)" --> Ctrl
    end

    Dal --> DB[("SQL Server local<br/>db/01..04 .sql")]
```

## Modèle de données

```mermaid
erDiagram
    Users ||--o{ Accounts : possède
    Events ||--o{ Markets : contient
    Events ||--o| Matches : "se joue (horloge, score)"
    Markets ||--o{ Selections : propose
    Selections ||--o{ Orders : reçoit
    Users ||--o{ Orders : passe
    Orders ||--o{ Matches : "apparié (matching)"
    Accounts ||--o{ LedgerEntries : écritures
```

> Les relations du schéma ER sont indicatives ; la référence reste `db/01-schema.sql`.

## Flux d'un ordre

```mermaid
sequenceDiagram
    actor U as Utilisateur
    participant W as Angular
    participant C as OrdersController
    participant S as OrderService
    participant D as OrderDal / LedgerDal
    participant DB as SQL Server

    U->>W: place un ordre back/lay
    W->>C: POST /api/orders (header user via interceptor)
    C->>S: PlaceOrder
    S->>D: vérifie solde, insère l'ordre
    S->>D: cherche ordres opposés (matching)
    D->>DB: INSERT Orders / Matches / LedgerEntries
    S-->>C: résultat
    C-->>W: 200
```
