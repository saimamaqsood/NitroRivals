USE NitroRivalsDB;
GO

-- Stores the finishing position of EVERY car (player + AI) in each cup round.
-- The cup ranking (who is top 4 / top 3) is calculated from this table.
IF OBJECT_ID('dbo.CupRoundResults', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.CupRoundResults
    (
        ResultId    INT IDENTITY(1,1) PRIMARY KEY,
        StandingId  INT          NOT NULL,
        RoundNumber INT          NOT NULL,
        DriverName  NVARCHAR(50) NOT NULL,
        IsPlayer    BIT          NOT NULL DEFAULT 0,
        Position    INT          NOT NULL,
        Points      INT          NOT NULL,
        CONSTRAINT FK_CupRoundResults_Standing
            FOREIGN KEY (StandingId) REFERENCES dbo.CupStandings(StandingId) ON DELETE CASCADE,
        CONSTRAINT UQ_CupRoundResults UNIQUE (StandingId, RoundNumber, DriverName)
    );
END
GO