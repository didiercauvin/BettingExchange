USE BettingExchange;
GO

-- Les ids doivent TOUJOURS repartir de 1, que la base soit neuve ou déjà utilisée.
-- (DBCC CHECKIDENT ... RESEED, 0 donne 0 sur une table jamais utilisée, et 1 sinon.)
--  - Users / Events / Markets / Selections : ids posés explicitement (IDENTITY_INSERT).
--  - Orders / Matches / LedgerEntries : on ne réinitialise que si la table contenait des lignes (=> prochain id = 1).
DECLARE @ordersHad BIT = CASE WHEN EXISTS (SELECT 1 FROM Orders) THEN 1 ELSE 0 END;
DECLARE @matchesHad BIT = CASE WHEN EXISTS (SELECT 1 FROM Matches) THEN 1 ELSE 0 END;
DECLARE @ledgerHad BIT = CASE WHEN EXISTS (SELECT 1 FROM LedgerEntries) THEN 1 ELSE 0 END;

DELETE FROM LedgerEntries; DELETE FROM Matches; DELETE FROM Orders;
DELETE FROM Selections; DELETE FROM Markets; DELETE FROM Events;
DELETE FROM Accounts; DELETE FROM Users;

IF @ledgerHad = 1 DBCC CHECKIDENT ('LedgerEntries', RESEED, 0) WITH NO_INFOMSGS;
IF @matchesHad = 1 DBCC CHECKIDENT ('Matches', RESEED, 0) WITH NO_INFOMSGS;
IF @ordersHad = 1 DBCC CHECKIDENT ('Orders', RESEED, 0) WITH NO_INFOMSGS;

SET IDENTITY_INSERT Users ON;
INSERT INTO Users (Id, Username, IsAdmin, IsBot) VALUES
 (1, 'admin', 1, 0), (2, 'alice', 0, 0), (3, 'bob', 0, 0), (4, 'carol', 0, 0),
 (5, 'bot1', 0, 1), (6, 'bot2', 0, 1);
SET IDENTITY_INSERT Users OFF;
DBCC CHECKIDENT ('Users', RESEED, 6) WITH NO_INFOMSGS;

-- 1 000,00 EUR par utilisateur (100000 centimes), 100 000,00 pour les bots (liquidité)
INSERT INTO Accounts (UserId, Balance, Exposure)
SELECT Id, CASE WHEN IsBot = 1 THEN 10000000 ELSE 100000 END, 0 FROM Users;

INSERT INTO LedgerEntries (UserId, Type, Amount, Description)
SELECT UserId, 'DEPOSIT', Balance, N'Dépôt initial' FROM Accounts;

SET IDENTITY_INSERT Events ON;
INSERT INTO Events (Id, Name, StartTime) VALUES
 (1, N'PSG - Marseille',  DATEADD(DAY, 1, SYSUTCDATETIME())),
 (2, N'Lyon - Monaco',    DATEADD(DAY, 2, SYSUTCDATETIME())),
 (3, N'Lille - Nantes',   DATEADD(DAY, 3, SYSUTCDATETIME()));
SET IDENTITY_INSERT Events OFF;
DBCC CHECKIDENT ('Events', RESEED, 3) WITH NO_INFOMSGS;

-- Un marché "Match Odds" par événement (même id que l'événement)
SET IDENTITY_INSERT Markets ON;
INSERT INTO Markets (Id, EventId, Name, Status)
SELECT Id, Id, 'Match Odds', 'OPEN' FROM Events;
SET IDENTITY_INSERT Markets OFF;
DBCC CHECKIDENT ('Markets', RESEED, 3) WITH NO_INFOMSGS;

-- 3 sélections par marché : Domicile / Nul / Extérieur (ids 1..9)
SET IDENTITY_INSERT Selections ON;
INSERT INTO Selections (Id, MarketId, Name)
SELECT (m.Id - 1) * 3 + s.Ord, m.Id, s.Name
FROM Markets m
JOIN Events e ON e.Id = m.EventId
CROSS APPLY (VALUES
    (1, LEFT(e.Name, CHARINDEX(' - ', e.Name) - 1)),
    (2, N'Match nul'),
    (3, SUBSTRING(e.Name, CHARINDEX(' - ', e.Name) + 3, 200))
) s(Ord, Name);
SET IDENTITY_INSERT Selections OFF;
DBCC CHECKIDENT ('Selections', RESEED, 9) WITH NO_INFOMSGS;
GO
