-- Migration : score simulé des matchs (base créée avant cette fonctionnalité). Rejouable.
USE BettingExchange;
GO
IF COL_LENGTH('Events', 'HomeGoals') IS NULL
    ALTER TABLE Events ADD HomeGoals INT NOT NULL CONSTRAINT DF_Events_HomeGoals DEFAULT 0;
GO
IF COL_LENGTH('Events', 'AwayGoals') IS NULL
    ALTER TABLE Events ADD AwayGoals INT NOT NULL CONSTRAINT DF_Events_AwayGoals DEFAULT 0;
GO
