# Betting Exchange (démo)

Application de betting exchange style Betfair, conçue comme base de démos de refactoring
(v1 volontairement « legacy » : Controller -> Service -> DAL).

## Prérequis
- .NET SDK 11, Node 24+, SQL Server (instance locale, authentification Windows)

## Base de données
```
sqlcmd -S localhost -E -C -i db/01-schema.sql   # crée la base BettingExchange (détruit les tables existantes)
sqlcmd -S localhost -E -C -i db/02-seed.sql     # données de démo ; rejouable pour remettre la démo à zéro
sqlcmd -S localhost -E -C -i db/03-match-clock.sql  # migration : horloge de match (base créée avant cette fonctionnalité)
sqlcmd -S localhost -E -C -i db/04-score.sql        # migration : score des matchs (base créée avant cette fonctionnalité)
```

## Lancer (Aspire)
```
dotnet run --project src/BettingExchange.AppHost --launch-profile http
```
- Dashboard Aspire : http://localhost:15510 (l'URL avec jeton est affichée au démarrage)
- Front Angular : http://localhost:4210 (le proxy de dev route `/api` vers l'API)
- API : http://localhost:5031

La chaîne de connexion SQL se règle dans `src/BettingExchange.AppHost/appsettings.json`.

## Outils de démo
- **Bots de liquidité** (`bot1`, `bot2`) : un `BackgroundService` de l'API anime les carnets (ordres passifs, annulations,
  appariements). Réglages dans `appsettings.json` (`Bots:Enabled`, `Bots:IntervalMs`).
- **Horloge des matchs** : temps de jeu **simulé et accéléré** (1 minute de jeu = 2 s réelles, soit ~3 min par match).
  Un match ne démarre **que sur décision de l'admin** (bouton « Coup d'envoi » de l'écran Admin ; `MatchClock:AutoStart` = `false`,
  à passer à `true` pour retrouver les coups d'envoi automatiques échelonnés). Une fois lancé, il passe par
  la mi-temps et se terminent à 90' : les marchés sont alors **réglés automatiquement selon le score final**.
  Des **buts** sont tirés au fil du match (modèle de Poisson, `MatchModel`) et le score s'affiche à côté du chrono. Les bots calculent
  leurs cotes à partir du score et du temps restant : un but fait bouger les cotes d'un coup, et elles dérivent ensuite avec le temps
  (le nul s'allonge, le favori raccourcit).
  Le chrono s'affiche dans la liste des marchés, le détail d'un marché et l'écran Admin. Admin : coup d'envoi immédiat,
  pause/reprise de l'horloge. Une fois les matchs terminés, utiliser « Réinitialiser la démo » pour rejouer un cycle.
  Réglages : `MatchClock:*` dans `appsettings.json`.
- **Suspension sur but** : à chaque but, le marché de l'événement est **suspendu 8 secondes** (`Suspensions:GoalSeconds`), puis rouvert,
  comme sur Betfair : pendant ce temps les nouveaux ordres sont refusés (annulation possible, Cash Out impossible) et l'écran affiche
  une bannière. Les bots recotent à la réouverture. Interrupteur dans l'Admin ; `Suspensions:Enabled` = `false` désactive la
  fonctionnalité (plus de suspension, plus d'interrupteur, API Admin en 404). Des suspensions aléatoires supplémentaires restent
  possibles via `Suspensions:ProbabilityPerSecond` (0 par défaut) ; elles ne touchent que des matchs en cours.
- **Écran Admin** (utilisateur `admin`) : règlement des marchés, activation/suspension des bots,
  **réinitialisation de la démo** (rejoue `db/02-seed.sql`, embarqué dans l'API).
- **Connexion sans mot de passe** : page `/login`, on saisit un pseudo ou on clique sur un compte de démo.
  Un pseudo inconnu crée un compte à 1 000 €. La session est propre à chaque onglet (`sessionStorage`) :
  on peut ouvrir deux onglets avec deux utilisateurs différents.
- **Cash Out du marché** (comme sur Betfair) : un bouton **au-dessus des lignes de sélection** affiche le résultat que l'on
  garantirait en sortant de tout le marché (après commission). Un clic ouvre un récapitulatif des ordres de sortie à placer,
  puis « Confirmer » les exécute (une sortie par sélection où l'on a une position ; endpoint `POST /api/markets/{id}/cashout`).
  Le résultat est ensuite identique quelle que soit l'issue.
- **Commission** (`CommissionPercent`, 5 % par défaut) : comme sur Betfair, elle est prélevée **sur le résultat net du joueur
  sur le marché, seulement s'il est positif** — jamais sur une perte, même si certains de ses paris étaient gagnants
  (cas d'une sortie de pari en perte). Tous les montants affichés dans le détail d'un marché (résultat sous chaque sélection,
  gain potentiel du ticket, résultats de sortie) sont **nets de commission** et suivent exactement le calcul du règlement.
  La sortie de pari égalise les résultats : le résultat annoncé est donc bien celui qui sera versé.
- **Mon compte** (`/account`, ou clic sur le solde dans la barre du haut) : soldes, ajout de cash fictif
  (1 € à 10 000 € par opération) et historique des mouvements (dépôts, règlements, commissions).
- Comptes de démo : `admin`, `alice`, `bob`, `carol` (1 000 €), bots (100 000 €, non connectables).

## Structure
- `src/BettingExchange.Api` : API ASP.NET Core (Controllers / Services / Dal / Models)
- `src/BettingExchange.AppHost` : orchestration Aspire (API + front)
- `src/BettingExchange.ServiceDefaults` : télémétrie, health checks, résilience HTTP
- `src/betting-exchange-web` : front Angular
- `db` : scripts SQL
