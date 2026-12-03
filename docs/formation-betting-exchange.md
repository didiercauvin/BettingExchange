# Formation : comprendre le betting exchange (avec la démo)

Chaque module explique un concept, le montre dans l'application et renvoie au code. Les exercices sont chiffrés :
on peut les rejouer à l'écran avec deux onglets (`alice` et `bob`, sessions séparées par onglet).
Tous les montants sont en euros ; la commission de la démo est de 5 %.

---

## Module 1 — Le principe : on parie contre d'autres joueurs, pas contre un bookmaker

Un bookmaker fixe les cotes et prend les paris. Dans un exchange, la plateforme ne fait que **mettre en relation** :
- le **Back** parie *pour* une issue (« Marseille gagne ») ;
- le **Lay** parie *contre* (« Marseille ne gagne pas ») : il joue le rôle du bookmaker.

Chaque pari apparié a donc **deux côtés** : ce que l'un gagne, l'autre le perd. La plateforme gagne uniquement une
**commission** sur les gains nets.

> Dans l'écran : la colonne bleue « Pour (Back) » est ce qu'on peut backer, la rose « Contre (Lay) » ce qu'on peut layer.

---

## Module 2 — Back et Lay : les formules

| | Back | Lay |
|---|---|---|
| Ce que tu saisis | ta mise | **la mise du backer** (pas ta perte) |
| Si tu as raison | mise × (cote − 1) | la mise du backer |
| Si tu as tort | − ta mise | − mise × (cote − 1) = **responsabilité** |

**Exercice 2.1** — Back 100 € à 3,00. Gain 200 € (hors commission), perte 100 €.
**Exercice 2.2** — Lay 100 € à 3,00. Gain 100 €, perte 200 € (la responsabilité, bloquée sur ton compte).

Le même pari vu des deux côtés : le backer de 2.1 et le layer de 2.2 sont en face l'un de l'autre. Les 200 € que
gagne l'un sont les 200 € que perd l'autre ; les 100 € gagnés par le layer sont les 100 € misés par le backer.

> Code : `OrderService.Liability` calcule `taille × (cote − 1)`.

---

## Module 3 — Le carnet d'ordres et l'appariement

Chaque sélection (PSG, Match nul, Marseille) a son carnet. Un ordre est soit **apparié** tout de suite, soit
**en attente** (OPEN).

Règles de la démo :
1. Un Back s'apparie avec un Lay en attente dont la cote est **supérieure ou égale** à la sienne
   (le backer veut au moins sa cote) ; un Lay avec un Back dont la cote est **inférieure ou égale**.
2. **Priorité prix puis ancienneté** : on prend d'abord le meilleur prix, puis l'ordre le plus ancien à ce prix.
3. **On est toujours servi au prix de l'ordre en attente**, jamais au sien. Un Lay à 1,73 qui rencontre un Back
   à 1,72 est apparié à 1,72 (meilleur pour le layer : sa responsabilité est plus faible).
4. Un ordre peut être **partiellement apparié** : la part appariée devient un pari, le reste attend (statut OPEN).
5. Pas d'auto-appariement : tes propres ordres ne s'apparient pas entre eux.
6. Mise minimale 1,00 €, cotes de 1,01 à 1000, 2 décimales.

**Exercice 3.1** — Alice pose un Back 50 € à 3,00 (il attend). Bob pose un Lay 80 € à 2,90 : rien ne se passe (3,00 > 2,90,
ils ne s'accordent pas). Bob repasse un Lay 80 € à 3,00 : 50 € sont appariés à 3,00, il reste 30 € en attente.

**Pourquoi trois niveaux par côté ?** On affiche les 3 meilleurs prix de chaque côté, avec la liquidité cumulée à chaque
prix. Le « meilleur » est le premier niveau.

> Code : `OrderService.PlaceOrder` (boucle d'appariement), `OrderDal.FindBestOpposite`, `MatchingLock` (verrou global).

---

## Module 4 — L'argent : solde, exposition et blocage de fonds

Chaque compte a un **solde** et une **exposition** (le maximum qu'on peut perdre). On ne peut pas parier si
`exposition > solde`.

L'exposition d'un joueur = ce que bloquent ses **ordres en attente** (pour un Back : la mise restante ; pour un Lay :
la responsabilité restante) + la **pire perte possible** de ses paris appariés.

Point clé : la pire perte est calculée **sur l'ensemble du marché**, pas pari par pari. Backer un camp et layer un
autre se compensent, donc on ne bloque pas la somme des deux.

**Exercice 4.1** — Alice backe PSG 100 € à 2,00 (appariée avec Bob), puis layer PSG 100 € à 2,00 (appariée avec Carol) : ses deux
positions se compensent exactement, l'exposition liée à ce marché retombe à 0 (l'exposition affichée au compte additionne tous les marchés où l'on a des positions). (Elle ne peut pas s'apparier avec elle-même : ses deux ordres
attendraient dans le carnet.)

> Code : `AccountDal.RecalcExposure`. Vérification du solde après appariement (rollback si insuffisant).

---

## Module 5 — Règlement et commission

À la fin du match le marché est **réglé** : une sélection gagne (`IsWinner`), les autres perdent.
Pour chaque joueur, on calcule son **résultat net sur le marché** en additionnant tous ses paris.

**Commission (5 %) : seulement sur un résultat net positif.** Jamais sur une perte, même si certains paris du
joueur étaient gagnants (cas d'un joueur sorti de sa position en perte). C'est la règle de Betfair.

**Exercice 5.1** — Back 100 € à 2,20 sur PSG ; PSG gagne : gain 120 €, commission 6 €, tu reçois 114 €.
**Exercice 5.2** — Même pari, PSG perd : −100 €, aucune commission.

Les mouvements sont tracés dans le **journal** (`LedgerEntries` : DEPOSIT, SETTLEMENT, COMMISSION) : c'est ce qu'affiche
« Mon compte ». Contrôle d'intégrité : la somme des soldes = dépôts + commissions encaissées.

> Code : `SettlementService`, `OrderService.Commission`.

---

## Module 6 — Le Cash Out : sortir avant la fin

Sortir d'un pari = **prendre la position inverse** pour que le résultat soit identique quelle que soit l'issue.
On « verrouille » un gain ou une perte limitée.

Pour une sélection, on note W le résultat si elle gagne et L si elle ne gagne pas.
- Si W > L : on **Lay** une mise H = (W − L) / c ;
- Si W < L : on **Back** une mise H = (L − W) / c ;
où c est le prix disponible en face.

**Exercice 6.1** (cote en ta faveur) — Back 100 € à 2,20 sur PSG. La cote passe à 2,00. W = +120, L = −100.
Tu layes 110 € à 2,00 : W' = 120 − 110 = +10, L' = −100 + 110 = +10. Gain garanti 10 € (9,50 € après commission).
**Exercice 6.2** (cote contre toi) — Lay 100 € à 2,00 (W = −100, L = +100), puis la cote tombe à 1,96. Sortie complète : Back
102,04 € à 1,96, soit W' = −100 + 102,04 × 0,96 ≈ −2,04 et L' = 100 − 102,04 = −2,04. Perte limitée à 2,04 € au lieu de
risquer 100 €. (Une sortie *partielle* de 34 € à 1,96 laisse un résultat différent selon l'issue : −67,36 € si la sélection gagne.)

Ce que fait le bouton **Cash Out du marché** :
- il sort de **chaque** sélection où on a un pari apparié (les positions sont additives) ;
- il parcourt le carnet **niveau par niveau** si le meilleur prix n'a pas assez de liquidité ;
- il **annule d'abord** la part non appariée de tes ordres du marché ;
- il affiche `Cash Out` (fonds immobilisés + profit) et `Profit` / `Perte` (le résultat garanti, après commission) ;
- au survol, les lignes de sélection montrent le résultat avec une flèche `→`.

> Code : `CashOutService` (calcul + exécution), `market-detail.ts` (`marketCashOut()`, aperçu).

---

## Module 7 — Le match simulé : score, horloge et cotes qui bougent

- Le temps de jeu est **accéléré** (1 minute de jeu = 2 s). Phases : à venir, 1re mi-temps, mi-temps, 2e mi-temps, terminé.
- Les buts sont tirés au hasard (cadence de Poisson : ~1,6 but pour le domicile, ~1,3 pour l'extérieur par match).
- À la fin, les marchés sont **réglés automatiquement sur le score final**.
- Les **bots** calculent la juste cote de chaque issue à partir du score et du temps restant :
  un but fait bouger les cotes d'un coup ; ensuite, sans but, le nul s'allonge et le favori raccourcit.

**Exercice 7.1** — Prends un match en cours. Place un Back sur le favori, attends un but contre lui : sa cote monte,
ton Cash Out affiche une perte. Si le favori marque, la cote baisse et le Cash Out passe en profit.

> Code : `MatchModel`, `MatchClockService`, `BotService`.

---

## Récapitulatif d'un pari de bout en bout

1. L'ordre arrive (`POST /api/orders`).
2. Le verrou global est pris, l'appariement parcourt le carnet adverse.
3. Chaque appariement crée un enregistrement `Matches` et met à jour `SizeMatched` des deux ordres.
4. L'exposition des joueurs touchés est recalculée ; si elle dépasse le solde, tout est annulé (rollback).
5. Ce qui n'est pas apparié reste OPEN dans le carnet.
6. À la fin du match : règlement par joueur, commission sur le net positif, écritures au journal.

---

# Ce qui manque par rapport à un vrai exchange

Pour garder la démo simple, plusieurs notions de Betfair sont absentes. À nous de dire lesquelles on ajoute.

## Fonctionnalités de marché
| Manque | Intérêt |
|---|---|
| **Suspension automatique** sur but, carton rouge, penalty | Évite que des joueurs parient sur une information déjà connue (retirée volontairement de la démo). |
| **Délai en jeu** (5 à 8 s avant la prise en compte d'un ordre) | Protège contre l'avantage de celui qui voit l'action avant les autres. |
| **Autres marchés** (plus/moins de buts, score exact, double chance, handicap) | Un exchange propose plusieurs marchés par match, liés entre eux. |
| **Résultats particuliers** : match annulé / sélection retirée (void), égalité parfaite, règles de déduction (« Rule 4 ») | Cas réels de règlement qui ne sont pas « un gagnant et des perdants ». |
| **Échelle de cotes officielle** (pas de 0,01 de 1,01 à 2, puis 0,02, 0,05…) | La démo accepte toute cote à 2 décimales. |

## Ordres
| Manque | Intérêt |
|---|---|
| **Persistance des ordres** : annuler à la mise en jeu, garder, « Betfair Starting Price » | Choisir ce qu'il advient d'un ordre non apparié au coup d'envoi. |
| **Modifier un ordre** (changer la cote ou la mise) | La démo oblige à annuler puis recréer. |
| **Fill-or-kill / mise minimale par ordre** | Ordres qui s'apparient entièrement ou pas du tout. |
| **Annulation partielle** | Réduire un ordre sans le supprimer. |

## Argent et risque
| Manque | Intérêt |
|---|---|
| **Comptabilité en partie double** | Aujourd'hui un journal par joueur ; un vrai exchange a un compte plateforme et des écritures équilibrées. |
| **Limites et responsabilité maximale par marché** | Limiter l'exposition d'un joueur ou la liquidité qu'un joueur peut offrir. |
| **Commission variable** (remise selon le volume, base de calcul par marché) | La démo a un taux unique. |
| **Retraits, KYC, jeu responsable** | Hors périmètre d'une démo, mais indispensables en production. |

## Technique
| Manque | Intérêt |
|---|---|
| **Verrou global unique** | Simple mais ne passe pas à l'échelle : un vrai moteur partitionne par marché. |
| **Atomicité du Cash Out** | Les sorties sont enchaînées ordre par ordre ; un autre joueur peut prendre la liquidité entre deux niveaux. |
| **Temps réel** (WebSocket / flux de prix) | L'écran interroge l'API toutes les quelques secondes. |
| **Idempotence et audit des ordres** | Éviter un double envoi, tracer qui a fait quoi. |
| **Vraie authentification** | Aujourd'hui un simple en-tête `X-User-Id`. |

> Les points techniques correspondent aux `// TODO(refacto)` laissés volontairement dans le code : c'est la matière
> des démos de refactoring.

## Pistes pour la suite
1. Ajouter un **deuxième marché** (plus/moins de 2,5 buts) lié au score : montre les marchés corrélés.
2. Réintroduire la **suspension sur but** (quelques secondes) avec un **délai en jeu** : le cœur du fair-play d'un exchange.
3. Gérer l'**annulation d'un match** (void) : tous les paris sont rendus, sans commission.
4. Faire passer le Cash Out dans **une seule transaction**.
