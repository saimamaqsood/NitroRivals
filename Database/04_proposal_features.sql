-- Run on the game database after 03_race_progress.sql. Safe to run again.
SET XACT_ABORT ON;
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
BEGIN TRANSACTION;

IF COL_LENGTH('dbo.Vehicles', 'VehicleClass') IS NULL
    ALTER TABLE dbo.Vehicles ADD VehicleClass NVARCHAR(12) NOT NULL
        CONSTRAINT DF_Vehicles_Class DEFAULT N'Sports'
        CONSTRAINT CK_Vehicles_Class CHECK (VehicleClass IN (N'Sports', N'Muscle', N'Truck'));

IF COL_LENGTH('dbo.ChampionshipCups', 'TotalRounds') IS NULL
BEGIN
    ALTER TABLE dbo.ChampionshipCups ADD
        TotalRounds INT NOT NULL CONSTRAINT DF_ChampionshipCups_TotalRounds DEFAULT 3
            CONSTRAINT CK_ChampionshipCups_TotalRounds CHECK (TotalRounds BETWEEN 3 AND 5),
        AiDifficulty INT NOT NULL CONSTRAINT DF_ChampionshipCups_Ai DEFAULT 3
            CONSTRAINT CK_ChampionshipCups_Ai CHECK (AiDifficulty BETWEEN 1 AND 10),
        IsActive BIT NOT NULL CONSTRAINT DF_ChampionshipCups_Active DEFAULT 1;
    EXEC(N'UPDATE dbo.ChampionshipCups SET AiDifficulty = LEAST(10, GREATEST(1, RequiredTierOrder * 2))');
END;

IF OBJECT_ID('dbo.CK_CupStandings_CompletedRounds', 'C') IS NOT NULL
BEGIN
    ALTER TABLE dbo.CupStandings DROP CONSTRAINT CK_CupStandings_CompletedRounds;
    ALTER TABLE dbo.CupStandings ADD CONSTRAINT CK_CupStandings_RoundRange CHECK (CompletedRounds BETWEEN 0 AND 5);
END;

IF OBJECT_ID('dbo.CK_PlayerVehicles_PartLevels', 'C') IS NULL
    ALTER TABLE dbo.PlayerVehicles ADD CONSTRAINT CK_PlayerVehicles_PartLevels CHECK (
        EngineLevel BETWEEN 0 AND 5 AND TireLevel BETWEEN 0 AND 5 AND NitroLevel BETWEEN 0 AND 5);

IF OBJECT_ID('dbo.CoinLog', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.CoinLog (
        CoinLogId BIGINT IDENTITY PRIMARY KEY,
        PlayerId INT NOT NULL REFERENCES dbo.Players(PlayerId),
        OldBalance INT NOT NULL,
        NewBalance INT NOT NULL,
        DeltaAmount AS (NewBalance - OldBalance),
        ChangedAt DATETIME2 NOT NULL CONSTRAINT DF_CoinLog_ChangedAt DEFAULT SYSUTCDATETIME()
    );
    CREATE INDEX IX_CoinLog_Player ON dbo.CoinLog(PlayerId, CoinLogId DESC);
END;

IF COL_LENGTH('dbo.RaceResults', 'LevelId') IS NULL
    ALTER TABLE dbo.RaceResults ADD
        LevelId INT NULL CONSTRAINT FK_RaceResults_Level REFERENCES dbo.LadderLevels(LevelId),
        CupEntryId INT NULL CONSTRAINT FK_RaceResults_CupEntry REFERENCES dbo.CupStandings(StandingId),
        CupRound INT NULL CONSTRAINT CK_RaceResults_CupRound CHECK (CupRound BETWEEN 1 AND 5);

IF OBJECT_ID('dbo.CK_RaceResults_EventDetails', 'C') IS NULL
    EXEC(N'ALTER TABLE dbo.RaceResults WITH NOCHECK ADD CONSTRAINT CK_RaceResults_EventDetails CHECK (
        (Mode = N''Level'' AND LevelId IS NOT NULL AND CupEntryId IS NULL AND CupRound IS NULL)
        OR (Mode = N''Cup'' AND LevelId IS NULL AND CupEntryId IS NOT NULL AND CupRound IS NOT NULL)
        OR (Mode IN (N''QuickRace'', N''TimeTrial'') AND LevelId IS NULL AND CupEntryId IS NULL AND CupRound IS NULL))');

-- Bronze cups have five racers. Keep the four-place limit on other race modes.
DECLARE @OldPositionConstraints NVARCHAR(MAX);
SELECT @OldPositionConstraints = STRING_AGG(
    CAST(N'ALTER TABLE dbo.RaceResults DROP CONSTRAINT ' + QUOTENAME(name) AS NVARCHAR(MAX)), N';')
FROM sys.check_constraints
WHERE parent_object_id = OBJECT_ID(N'dbo.RaceResults')
    AND REPLACE(definition, N' ', N'') = N'([Position]>=(1)AND[Position]<=(4))';
IF @OldPositionConstraints IS NOT NULL
    EXEC sys.sp_executesql @OldPositionConstraints;

IF OBJECT_ID('dbo.CK_RaceResults_PositionByMode', 'C') IS NULL
    ALTER TABLE dbo.RaceResults ADD CONSTRAINT CK_RaceResults_PositionByMode
        CHECK (Position BETWEEN 1 AND 4 OR (Mode = N'Cup' AND Position = 5));

-- Dynamic SQL allows use immediately after adding VehicleClass on an existing database.
EXEC(N'
    INSERT dbo.Vehicles (VehicleName, UnlockPriceCoins, TopSpeed, Handling, NitroCapacity, VehicleClass)
    SELECT n.VehicleName, n.Price, n.Speed, n.Handling, n.Nitro, n.VehicleClass
    FROM (VALUES
        (N''Iron Viper'', 850, 172, 82, 125, N''Muscle''),
        (N''Rally Titan'', 1250, 180, 113, 145, N''Truck''),
        (N''Apex RS'', 2400, 199, 95, 155, N''Sports'')
    ) n (VehicleName, Price, Speed, Handling, Nitro, VehicleClass)
    WHERE NOT EXISTS (SELECT 1 FROM dbo.Vehicles v WHERE v.VehicleName = n.VehicleName);');

COMMIT TRANSACTION;
GO

CREATE OR ALTER TRIGGER dbo.trg_CoinLog ON dbo.Players
AFTER UPDATE
AS
BEGIN
    SET NOCOUNT ON;
    IF NOT UPDATE(Coins) RETURN;
    INSERT dbo.CoinLog (PlayerId, OldBalance, NewBalance)
    SELECT i.PlayerId, d.Coins, i.Coins
    FROM inserted i JOIN deleted d ON d.PlayerId = i.PlayerId
    WHERE i.Coins <> d.Coins;
END;
GO

CREATE OR ALTER TRIGGER dbo.trg_NoNegativeCoins ON dbo.Players
AFTER INSERT, UPDATE
AS
BEGIN
    SET NOCOUNT ON;
    IF EXISTS (SELECT 1 FROM inserted WHERE Coins < 0)
        THROW 50034, 'A coin balance cannot be negative.', 1;
END;
GO

CREATE OR ALTER TRIGGER dbo.trg_UpdateRankTier ON dbo.Players
AFTER UPDATE
AS
BEGIN
    SET NOCOUNT ON;
    IF NOT UPDATE(NitroPoints) RETURN;
    UPDATE p SET CurrentTierId = t.TierId
    FROM dbo.Players p
    JOIN inserted i ON i.PlayerId = p.PlayerId
    JOIN deleted d ON d.PlayerId = i.PlayerId
    CROSS APPLY (SELECT TOP 1 TierId FROM dbo.Tiers WHERE MinPoints <= i.NitroPoints
                 ORDER BY MinPoints DESC, TierOrder DESC) t
    WHERE i.NitroPoints <> d.NitroPoints AND (p.CurrentTierId IS NULL OR p.CurrentTierId <> t.TierId);
END;
GO

CREATE OR ALTER TRIGGER dbo.trg_CheckUpgradeLevel ON dbo.PlayerVehicles
AFTER INSERT, UPDATE
AS
BEGIN
    SET NOCOUNT ON;
    IF EXISTS (SELECT 1 FROM inserted WHERE EngineLevel NOT BETWEEN 0 AND 5
        OR TireLevel NOT BETWEEN 0 AND 5 OR NitroLevel NOT BETWEEN 0 AND 5)
        THROW 50032, 'Upgrade levels must be between zero and five.', 1;
END;
GO

CREATE OR ALTER PROCEDURE dbo.sp_BuyCar @PlayerId INT, @CarId INT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    BEGIN TRANSACTION;
    DECLARE @Balance INT = (SELECT Coins FROM dbo.Players WITH (UPDLOCK, HOLDLOCK) WHERE PlayerId = @PlayerId);
    IF @Balance IS NULL THROW 50031, 'Your player profile was not found.', 1;
    IF EXISTS (SELECT 1 FROM dbo.PlayerVehicles WHERE PlayerId = @PlayerId AND VehicleId = @CarId)
        THROW 50035, 'You already own this car.', 1;
    DECLARE @Price INT = (SELECT UnlockPriceCoins FROM dbo.Vehicles WHERE VehicleId = @CarId);
    IF @Price IS NULL THROW 50031, 'The selected car was not found.', 1;
    IF @Balance < @Price THROW 50033, 'You do not have enough coins to buy this car.', 1;

    UPDATE dbo.Players SET Coins = Coins - @Price WHERE PlayerId = @PlayerId;
    INSERT dbo.PlayerVehicles (PlayerId, VehicleId, UpgradeLevel, IsEquipped)
    VALUES (@PlayerId, @CarId, 0, 0);
    DECLARE @PlayerCarId INT = SCOPE_IDENTITY();
    COMMIT TRANSACTION;
    SELECT @PlayerCarId;
END;
GO

CREATE OR ALTER PROCEDURE dbo.sp_UpgradeCar @PlayerId INT, @PlayerCarId INT, @Part NVARCHAR(8)
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    IF @Part IS NULL OR @Part NOT IN (N'Engine', N'Tire', N'Nitro')
        THROW 50036, 'Unknown upgrade part.', 1;
    BEGIN TRANSACTION;
    DECLARE @Balance INT = (SELECT Coins FROM dbo.Players WITH (UPDLOCK, HOLDLOCK) WHERE PlayerId = @PlayerId);
    DECLARE @Level INT = (
        SELECT CASE @Part WHEN N'Engine' THEN EngineLevel WHEN N'Tire' THEN TireLevel ELSE NitroLevel END
        FROM dbo.PlayerVehicles WHERE PlayerVehicleId = @PlayerCarId AND PlayerId = @PlayerId);
    IF @Level IS NULL OR @Balance IS NULL THROW 50031, 'This car is no longer in your garage.', 1;
    IF @Level >= 5 THROW 50032, 'This upgrade is already at the maximum level.', 1;
    DECLARE @Cost INT = (@Level + 1) * 100;
    IF @Balance < @Cost THROW 50033, 'You do not have enough coins for this upgrade.', 1;

    UPDATE dbo.Players SET Coins = Coins - @Cost WHERE PlayerId = @PlayerId;
    UPDATE dbo.PlayerVehicles
    SET EngineLevel = EngineLevel + CASE WHEN @Part = N'Engine' THEN 1 ELSE 0 END,
        TireLevel = TireLevel + CASE WHEN @Part = N'Tire' THEN 1 ELSE 0 END,
        NitroLevel = NitroLevel + CASE WHEN @Part = N'Nitro' THEN 1 ELSE 0 END
    WHERE PlayerVehicleId = @PlayerCarId AND PlayerId = @PlayerId;
    COMMIT TRANSACTION;
END;
GO

CREATE OR ALTER PROCEDURE dbo.sp_EnterCup @PlayerId INT, @CupId INT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    BEGIN TRANSACTION;
    DECLARE @Balance INT, @Tier INT;
    SELECT @Balance = p.Coins, @Tier = COALESCE(t.TierOrder, 1)
    FROM dbo.Players p WITH (UPDLOCK, HOLDLOCK) LEFT JOIN dbo.Tiers t ON t.TierId = p.CurrentTierId
    WHERE p.PlayerId = @PlayerId;
    IF @Balance IS NULL THROW 50031, 'Your player profile was not found.', 1;
    IF EXISTS (SELECT 1 FROM dbo.CupStandings WHERE PlayerId = @PlayerId AND CupId = @CupId)
        THROW 50037, 'You have already entered this cup.', 1;
    DECLARE @Fee INT = (SELECT EntryFeeCoins FROM dbo.ChampionshipCups WITH (UPDLOCK)
        WHERE CupId = @CupId AND IsActive = 1 AND (IsUnlockedByDefault = 1 OR RequiredTierOrder <= @Tier));
    IF @Fee IS NULL THROW 50038, 'This cup is unavailable at your current rank.', 1;
    IF @Balance < @Fee THROW 50033, 'You do not have enough coins to enter this cup.', 1;

    IF @Fee > 0 UPDATE dbo.Players SET Coins = Coins - @Fee WHERE PlayerId = @PlayerId;
    INSERT dbo.CupStandings (PlayerId, CupId, TotalPoints, IsChampion, UpdatedAt)
    VALUES (@PlayerId, @CupId, 0, 0, SYSUTCDATETIME());
    COMMIT TRANSACTION;
END;
GO

-- Invoked by sp_SaveRaceResult inside the same transaction as the wallet and result update.
CREATE OR ALTER PROCEDURE dbo.sp_FinishCup
    @PlayerId INT, @EntryId INT, @Round INT, @Points INT,
    @Prize INT OUTPUT, @Completed BIT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    IF @@TRANCOUNT = 0 THROW 50039, 'Cup progress must be saved with its race result.', 1;
    DECLARE @TotalRounds INT, @PrizePool INT, @PreviousPoints INT;
    SELECT @TotalRounds = c.TotalRounds, @PrizePool = c.PrizeCoins, @PreviousPoints = s.TotalPoints
    FROM dbo.CupStandings s WITH (UPDLOCK, HOLDLOCK)
    JOIN dbo.ChampionshipCups c ON c.CupId = s.CupId
    WHERE s.StandingId = @EntryId AND s.PlayerId = @PlayerId AND s.IsChampion = 0
        AND s.CompletedRounds = @Round - 1 AND @Round <= c.TotalRounds;
    IF @TotalRounds IS NULL THROW 50039, 'This cup round has already been recorded or is out of order.', 1;

    DECLARE @TotalPoints INT = CASE WHEN @Round = 1 THEN @Points ELSE @PreviousPoints + @Points END;
    SET @Completed = CASE WHEN @Round = @TotalRounds THEN 1 ELSE 0 END;
    DECLARE @Champion BIT = CASE WHEN @Completed = 1 AND @TotalPoints >= 100 + 35 * (@TotalRounds - 3)
        THEN 1 ELSE 0 END;
    SET @Prize = CASE WHEN @Champion = 1 THEN @PrizePool ELSE 0 END;
    UPDATE dbo.CupStandings SET CompletedRounds = @Round, TotalPoints = @TotalPoints,
        IsChampion = @Champion, UpdatedAt = SYSUTCDATETIME()
    WHERE StandingId = @EntryId;
END;
GO

CREATE OR ALTER PROCEDURE dbo.sp_SaveRaceResult
    @PlayerId INT, @TrackId INT, @VehicleId INT, @Mode NVARCHAR(16), @Position INT,
    @TimeMs INT, @Collected INT, @LevelId INT = NULL, @CupEntryId INT = NULL, @CupRound INT = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    IF @Mode IS NULL OR @Mode NOT IN (N'QuickRace', N'TimeTrial', N'Level', N'Cup')
        OR @Position NOT BETWEEN 1 AND CASE WHEN @Mode = N'Cup' THEN 5 ELSE 4 END
        OR @TimeMs <= 0 OR @Collected < 0
        THROW 50040, 'The race result is invalid.', 1;
    IF (@Mode = N'Level' AND (@LevelId IS NULL OR @CupEntryId IS NOT NULL OR @CupRound IS NOT NULL))
        OR (@Mode = N'Cup' AND (@CupEntryId IS NULL OR @CupRound IS NULL OR @LevelId IS NOT NULL))
        OR (@Mode IN (N'QuickRace', N'TimeTrial') AND (@LevelId IS NOT NULL OR @CupEntryId IS NOT NULL OR @CupRound IS NOT NULL))
        THROW 50040, 'The race result is missing the correct event details.', 1;

    DECLARE @Points INT = CASE @Position WHEN 1 THEN 50 WHEN 2 THEN 30 ELSE 15 END;
    DECLARE @RankPoints INT = CASE WHEN @Mode IN (N'Level', N'QuickRace') THEN @Points ELSE 0 END;
    DECLARE @CupPoints INT = CASE WHEN @Mode <> N'Cup' THEN 0 WHEN @Position = 5 THEN 10 ELSE @Points END;
    DECLARE @FinishReward INT = CASE WHEN @Mode = N'TimeTrial' THEN 60
        WHEN @Position = 1 THEN 150 WHEN @Position = 2 THEN 100 ELSE 60 END;
    DECLARE @CupPrize INT = 0, @LevelReward INT = 0, @Score INT = 0;
    DECLARE @CupCompleted BIT = 0, @UnlockedNext BIT = 0;

    BEGIN TRANSACTION;
    DECLARE @Player INT = (SELECT PlayerId FROM dbo.Players WITH (UPDLOCK, HOLDLOCK) WHERE PlayerId = @PlayerId);
    IF @Player IS NULL THROW 50031, 'Your player profile was not found.', 1;
    IF NOT EXISTS (SELECT 1 FROM dbo.PlayerVehicles WHERE PlayerId = @PlayerId AND VehicleId = @VehicleId)
        THROW 50031, 'The race car is no longer in your garage.', 1;

    IF @Mode = N'Cup'
        EXEC dbo.sp_FinishCup @PlayerId, @CupEntryId, @CupRound, @CupPoints, @CupPrize OUTPUT, @CupCompleted OUTPUT;

    IF @Mode = N'Level'
    BEGIN
        DECLARE @Target INT, @Reward INT, @LevelNumber INT, @WasCompleted BIT = 0;
        SELECT @Target = TargetScore, @Reward = RewardCoins, @LevelNumber = LevelNumber
        FROM dbo.LadderLevels WHERE LevelId = @LevelId;
        IF @Target IS NULL THROW 50030, 'This level was not found.', 1;

        SELECT @WasCompleted = IsCompleted
        FROM dbo.PlayerLevelProgress WHERE PlayerId = @PlayerId AND LevelId = @LevelId;
        IF @LevelNumber > 1 AND @WasCompleted = 0 AND NOT EXISTS (
            SELECT 1 FROM dbo.PlayerLevelProgress p
            JOIN dbo.LadderLevels l ON l.LevelId = p.LevelId
            WHERE p.PlayerId = @PlayerId AND p.IsCompleted = 1 AND l.LevelNumber = @LevelNumber - 1
        ) THROW 50041, 'Finish the previous level on the podium to unlock this level.', 1;

        SET @Score = CAST(@Target * CASE @Position WHEN 1 THEN 1.0
            WHEN 2 THEN 0.8 WHEN 3 THEN 0.55 ELSE 0.25 END AS INT) + @Collected * 5;
        DECLARE @Passed BIT = CASE WHEN @Position <= 3 THEN 1 ELSE 0 END;
        DECLARE @Stars TINYINT = 4 - @Position;
        UPDATE dbo.PlayerLevelProgress
        SET BestTimeMs = CASE WHEN BestTimeMs IS NULL OR @TimeMs < BestTimeMs THEN @TimeMs ELSE BestTimeMs END,
            BestScore = GREATEST(BestScore, @Score),
            StarsEarned = GREATEST(StarsEarned, @Stars),
            IsCompleted = CASE WHEN @Passed = 1 THEN 1 ELSE IsCompleted END
        WHERE PlayerId = @PlayerId AND LevelId = @LevelId;
        IF @@ROWCOUNT = 0
            INSERT dbo.PlayerLevelProgress (PlayerId, LevelId, IsCompleted, BestTimeMs, BestScore, StarsEarned)
            VALUES (@PlayerId, @LevelId, @Passed, @TimeMs, @Score, @Stars);

        IF @Passed = 1 AND @WasCompleted = 0
        BEGIN
            SET @LevelReward = @Reward;
            IF EXISTS (SELECT 1 FROM dbo.LadderLevels WHERE LevelNumber = @LevelNumber + 1)
                SET @UnlockedNext = 1;
        END;
    END;

    DECLARE @PreviousBest INT;
    IF @Mode = N'TimeTrial'
        SELECT @PreviousBest = MIN(TimeMs) FROM dbo.RaceResults
        WHERE PlayerId = @PlayerId AND TrackId = @TrackId AND Mode = N'TimeTrial';

    DECLARE @Earned INT = @FinishReward + @Collected + @LevelReward + @CupPrize;
    IF @RankPoints > 0
        UPDATE dbo.Players SET Coins = Coins + @Earned, NitroPoints = NitroPoints + @RankPoints
        WHERE PlayerId = @PlayerId;
    ELSE
        UPDATE dbo.Players SET Coins = Coins + @Earned WHERE PlayerId = @PlayerId;

    INSERT dbo.RaceResults (PlayerId, TrackId, VehicleId, Mode, Position, TimeMs, CoinsEarned, LevelId, CupEntryId, CupRound)
    VALUES (@PlayerId, @TrackId, @VehicleId, @Mode, @Position, @TimeMs, @Earned, @LevelId, @CupEntryId, @CupRound);

    DECLARE @Balance INT, @TierName NVARCHAR(50);
    SELECT @Balance = p.Coins, @TierName = COALESCE(t.TierName, N'Rookie')
    FROM dbo.Players p LEFT JOIN dbo.Tiers t ON t.TierId = p.CurrentTierId WHERE p.PlayerId = @PlayerId;
    COMMIT TRANSACTION;

    SELECT @Balance AS NewCoins, @Earned AS CoinsEarned, @FinishReward AS FinishReward,
        @LevelReward AS LevelReward, @CupPrize AS CupPrize, @CupCompleted AS CupCompleted,
        @RankPoints + @CupPoints AS PointsEarned, @TierName AS RankTier, @UnlockedNext AS UnlockedNextLevel,
        @Score AS Score, CASE WHEN @Mode = N'TimeTrial' THEN LEAST(COALESCE(@PreviousBest, @TimeMs), @TimeMs) END AS BestTimeMs,
        CAST(CASE WHEN @Mode = N'TimeTrial' AND (@PreviousBest IS NULL OR @TimeMs < @PreviousBest)
            THEN 1 ELSE 0 END AS BIT) AS PersonalRecord;
END;
GO

CREATE OR ALTER VIEW dbo.vw_RacesPerDay
AS
    SELECT CAST(PlayedAt AS DATE) AS RaceDate, COUNT(*) AS TotalRaces
    FROM dbo.RaceResults GROUP BY CAST(PlayedAt AS DATE);
GO

CREATE OR ALTER VIEW dbo.vw_WinRate
AS
    SELECT COALESCE(AVG(CASE WHEN Position = 1 THEN 100.0 ELSE 0.0 END), 0) AS WinRatePercent
    FROM dbo.RaceResults WHERE Mode <> N'TimeTrial';
GO

CREATE OR ALTER VIEW dbo.vw_MostUsedCar
AS
    SELECT v.VehicleId, v.VehicleName, COUNT(*) AS RaceCount
    FROM dbo.RaceResults r JOIN dbo.Vehicles v ON v.VehicleId = r.VehicleId
    GROUP BY v.VehicleId, v.VehicleName;
GO

CREATE OR ALTER VIEW dbo.vw_AvgTimeByTrack
AS
    SELECT t.TrackId, t.TrackName, COUNT(*) AS RaceCount,
        CAST(AVG(r.TimeMs / 1000.0) AS DECIMAL(10, 2)) AS AvgTimeSec
    FROM dbo.RaceResults r JOIN dbo.Tracks t ON t.TrackId = r.TrackId
    GROUP BY t.TrackId, t.TrackName;
GO

CREATE OR ALTER VIEW dbo.vw_CupCompletion
AS
    SELECT COALESCE(AVG(CASE WHEN s.CompletedRounds >= c.TotalRounds THEN 100.0 ELSE 0.0 END), 0) AS CupCompletionPercent
    FROM dbo.CupStandings s JOIN dbo.ChampionshipCups c ON c.CupId = s.CupId;
GO

CREATE OR ALTER VIEW dbo.vw_Leaderboard
AS
    WITH Ranked AS (
        SELECT p.Username, p.NitroPoints, COALESCE(t.TierName, N'Rookie') AS RankTier,
            ROW_NUMBER() OVER (ORDER BY p.NitroPoints DESC, p.PlayerId) AS Position
        FROM dbo.Players p LEFT JOIN dbo.Tiers t ON t.TierId = p.CurrentTierId
        WHERE p.IsVerified = 1
    )
    SELECT Position,
        CASE WHEN CHARINDEX('@', Username) > 0 OR LEN(TRIM(Username)) = 0
            THEN CONCAT(N'Racer ', Position) ELSE Username END AS RacerName,
        RankTier, NitroPoints AS RankPoints
    FROM Ranked;
GO
