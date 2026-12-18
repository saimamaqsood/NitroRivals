-- Run on the game database after creating the base schema. Safe to run again.
SET XACT_ABORT ON;
SET ANSI_NULLS ON;
SET ANSI_PADDING ON;
SET ANSI_WARNINGS ON;
SET ARITHABORT ON;
SET CONCAT_NULL_YIELDS_NULL ON;
SET QUOTED_IDENTIFIER ON;
SET NUMERIC_ROUNDABORT OFF;
BEGIN TRANSACTION;

IF COL_LENGTH('dbo.CupStandings', 'CompletedRounds') IS NULL
BEGIN
    ALTER TABLE dbo.CupStandings ADD CompletedRounds INT NOT NULL
        CONSTRAINT DF_CupStandings_CompletedRounds DEFAULT 0
        CONSTRAINT CK_CupStandings_CompletedRounds CHECK (CompletedRounds BETWEEN 0 AND 3);
    EXEC(N'UPDATE dbo.CupStandings SET CompletedRounds = 3 WHERE IsChampion = 1');
END;

IF COL_LENGTH('dbo.PlayerVehicles', 'EngineLevel') IS NULL
BEGIN
    ALTER TABLE dbo.PlayerVehicles ADD
        EngineLevel INT NOT NULL CONSTRAINT DF_PlayerVehicles_EngineLevel DEFAULT 0,
        TireLevel INT NOT NULL CONSTRAINT DF_PlayerVehicles_TireLevel DEFAULT 0,
        NitroLevel INT NOT NULL CONSTRAINT DF_PlayerVehicles_NitroLevel DEFAULT 0;
    EXEC(N'UPDATE dbo.PlayerVehicles
        SET EngineLevel = LEAST(5, GREATEST(0, UpgradeLevel)),
            TireLevel = LEAST(5, GREATEST(0, UpgradeLevel)),
            NitroLevel = LEAST(5, GREATEST(0, UpgradeLevel))');
END;

IF OBJECT_ID('dbo.RaceResults', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.RaceResults (
        ResultId BIGINT IDENTITY PRIMARY KEY,
        PlayerId INT NOT NULL REFERENCES dbo.Players(PlayerId),
        TrackId INT NOT NULL REFERENCES dbo.Tracks(TrackId),
        VehicleId INT NOT NULL REFERENCES dbo.Vehicles(VehicleId),
        Mode NVARCHAR(16) NOT NULL CHECK (Mode IN (N'QuickRace', N'TimeTrial', N'Level', N'Cup')),
        Position INT NOT NULL CHECK (Position BETWEEN 1 AND 4),
        TimeMs INT NOT NULL CHECK (TimeMs > 0),
        CoinsEarned INT NOT NULL CHECK (CoinsEarned >= 0),
        PlayedAt DATETIME2 NOT NULL CONSTRAINT DF_RaceResults_PlayedAt DEFAULT SYSUTCDATETIME()
    );
    CREATE INDEX IX_RaceResults_TrialBest ON dbo.RaceResults(PlayerId, TrackId, TimeMs)
        WHERE Mode = N'TimeTrial';
END;

COMMIT TRANSACTION;
