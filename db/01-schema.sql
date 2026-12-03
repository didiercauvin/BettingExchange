-- Schéma v1 (legacy volontaire : pas de FK exotiques, statuts en texte libre, montants en centimes)
IF DB_ID('BettingExchange') IS NULL CREATE DATABASE BettingExchange;
GO
USE BettingExchange;
GO

DROP TABLE IF EXISTS LedgerEntries;
DROP TABLE IF EXISTS Matches;
DROP TABLE IF EXISTS Orders;
DROP TABLE IF EXISTS Selections;
DROP TABLE IF EXISTS Markets;
DROP TABLE IF EXISTS Events;
DROP TABLE IF EXISTS Accounts;
DROP TABLE IF EXISTS Users;
GO

CREATE TABLE Users (
    Id          INT IDENTITY PRIMARY KEY,
    Username    NVARCHAR(50) NOT NULL UNIQUE,
    IsAdmin     BIT NOT NULL DEFAULT 0,
    IsBot       BIT NOT NULL DEFAULT 0
);

-- Montants en centimes. Balance = argent disponible + bloqué ; Exposure = montant bloqué par les ordres/positions ouverts.
CREATE TABLE Accounts (
    UserId      INT PRIMARY KEY REFERENCES Users(Id),
    Balance     BIGINT NOT NULL,
    Exposure    BIGINT NOT NULL DEFAULT 0
);

-- Phase : NOT_STARTED / FIRST_HALF / HALF_TIME / SECOND_HALF / FINISHED
-- GameSeconds : temps de jeu simulé écoulé, en secondes (0 à 5400)
CREATE TABLE Events (
    Id          INT IDENTITY PRIMARY KEY,
    Name        NVARCHAR(200) NOT NULL,
    StartTime   DATETIME2 NOT NULL,
    Phase       NVARCHAR(20) NOT NULL DEFAULT 'NOT_STARTED',
    GameSeconds INT NOT NULL DEFAULT 0,
    HomeGoals   INT NOT NULL DEFAULT 0,
    AwayGoals   INT NOT NULL DEFAULT 0
);

-- Status : OPEN / SUSPENDED / SETTLED
CREATE TABLE Markets (
    Id          INT IDENTITY PRIMARY KEY,
    EventId     INT NOT NULL REFERENCES Events(Id),
    Name        NVARCHAR(100) NOT NULL,
    Status      NVARCHAR(20) NOT NULL DEFAULT 'OPEN'
);

CREATE TABLE Selections (
    Id          INT IDENTITY PRIMARY KEY,
    MarketId    INT NOT NULL REFERENCES Markets(Id),
    Name        NVARCHAR(100) NOT NULL,
    IsWinner    BIT NULL
);

-- Side : BACK / LAY ; Status : OPEN / MATCHED / CANCELLED ; Size / SizeMatched en centimes
CREATE TABLE Orders (
    Id           BIGINT IDENTITY PRIMARY KEY,
    UserId       INT NOT NULL REFERENCES Users(Id),
    MarketId     INT NOT NULL REFERENCES Markets(Id),
    SelectionId  INT NOT NULL REFERENCES Selections(Id),
    Side         NVARCHAR(4) NOT NULL,
    Price        DECIMAL(7,2) NOT NULL,
    Size         BIGINT NOT NULL,
    SizeMatched  BIGINT NOT NULL DEFAULT 0,
    Status       NVARCHAR(20) NOT NULL DEFAULT 'OPEN',
    CreatedAt    DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME()
);
CREATE INDEX IX_Orders_Book ON Orders (SelectionId, Status, Side, Price, CreatedAt);

CREATE TABLE Matches (
    Id           BIGINT IDENTITY PRIMARY KEY,
    MarketId     INT NOT NULL,
    SelectionId  INT NOT NULL,
    BackOrderId  BIGINT NOT NULL REFERENCES Orders(Id),
    LayOrderId   BIGINT NOT NULL REFERENCES Orders(Id),
    Price        DECIMAL(7,2) NOT NULL,
    Size         BIGINT NOT NULL,
    MatchedAt    DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME()
);

-- Type : DEPOSIT / SETTLEMENT / COMMISSION
CREATE TABLE LedgerEntries (
    Id           BIGINT IDENTITY PRIMARY KEY,
    UserId       INT NOT NULL REFERENCES Users(Id),
    Type         NVARCHAR(20) NOT NULL,
    Amount       BIGINT NOT NULL,
    MarketId     INT NULL,
    Description  NVARCHAR(200) NULL,
    CreatedAt    DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME()
);
GO
