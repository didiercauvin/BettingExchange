-- Migration (non destructive) : horloge de match sur Events.
-- Inutile sur une base créée avec 01-schema.sql récent ; sert à mettre à niveau une base existante.
USE BettingExchange;
GO

IF COL_LENGTH('Events', 'Phase') IS NULL
    ALTER TABLE Events ADD Phase NVARCHAR(20) NOT NULL CONSTRAINT DF_Events_Phase DEFAULT 'NOT_STARTED';
GO

IF COL_LENGTH('Events', 'GameSeconds') IS NULL
    ALTER TABLE Events ADD GameSeconds INT NOT NULL CONSTRAINT DF_Events_GameSeconds DEFAULT 0;
GO
