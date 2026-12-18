-- Run on a new, empty NitroRivalsDB database with sqlcmd -b or SSMS.
SET XACT_ABORT ON;
SET ANSI_NULLS ON;
SET ANSI_PADDING ON;
SET ANSI_WARNINGS ON;
SET ARITHABORT ON;
SET CONCAT_NULL_YIELDS_NULL ON;
SET QUOTED_IDENTIFIER ON;
SET NUMERIC_ROUNDABORT OFF;
BEGIN TRANSACTION;

CREATE TABLE Tiers (
    TierId INT IDENTITY PRIMARY KEY,
    TierName NVARCHAR(50) NOT NULL UNIQUE,
    TierOrder INT NOT NULL UNIQUE,
    MinPoints INT NOT NULL,
    SpeedMultiplier DECIMAL(5,2) NOT NULL DEFAULT 1
);
CREATE TABLE Tracks (
    TrackId INT IDENTITY PRIMARY KEY,
    TrackName NVARCHAR(80) NOT NULL UNIQUE,
    LapCount INT NOT NULL DEFAULT 1,
    TrackLengthMeters INT NOT NULL CHECK (TrackLengthMeters > 0),
    DifficultyRating INT NOT NULL CHECK (DifficultyRating BETWEEN 1 AND 10)
);
CREATE TABLE Vehicles (
    VehicleId INT IDENTITY PRIMARY KEY,
    VehicleName NVARCHAR(80) NOT NULL UNIQUE,
    UnlockPriceCoins INT NOT NULL CHECK (UnlockPriceCoins >= 0),
    TopSpeed DECIMAL(6,2) NOT NULL,
    Handling DECIMAL(6,2) NOT NULL,
    NitroCapacity DECIMAL(6,2) NOT NULL
);
CREATE TABLE ChampionshipCups (
    CupId INT IDENTITY PRIMARY KEY,
    CupName NVARCHAR(80) NOT NULL,
    EntryFeeCoins INT NOT NULL DEFAULT 0 CHECK (EntryFeeCoins >= 0),
    PrizeCoins INT NOT NULL DEFAULT 0 CHECK (PrizeCoins >= 0),
    RequiredTierOrder INT NOT NULL DEFAULT 1,
    IsUnlockedByDefault BIT NOT NULL DEFAULT 0
);
CREATE TABLE LadderLevels (
    LevelId INT IDENTITY PRIMARY KEY,
    LevelNumber INT NOT NULL UNIQUE,
    LevelTitle NVARCHAR(80) NOT NULL,
    CupId INT NOT NULL REFERENCES ChampionshipCups(CupId),
    RequiredTierId INT NOT NULL REFERENCES Tiers(TierId),
    TargetScore INT NOT NULL,
    RewardCoins INT NOT NULL DEFAULT 100
);
CREATE TABLE Players (
    PlayerId INT IDENTITY PRIMARY KEY,
    Username NVARCHAR(50) NOT NULL UNIQUE,
    Email NVARCHAR(100) NULL,
    Coins INT NOT NULL DEFAULT 0 CHECK (Coins >= 0),
    NitroPoints INT NOT NULL DEFAULT 0,
    CurrentTierId INT NULL REFERENCES Tiers(TierId),
    CurrentLevelId INT NULL REFERENCES LadderLevels(LevelId),
    CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
    PwdHash VARBINARY(64) NULL,
    PwdSalt VARBINARY(32) NULL,
    IsVerified BIT NOT NULL DEFAULT 0
);
CREATE UNIQUE INDEX UX_Players_Email ON Players(Email) WHERE Email IS NOT NULL;
CREATE TABLE Admins (
    AdminId INT IDENTITY PRIMARY KEY,
    Username NVARCHAR(50) NOT NULL UNIQUE,
    PwdHash VARBINARY(64) NOT NULL,
    PwdSalt VARBINARY(32) NOT NULL
);
CREATE TABLE OtpCodes (
    OtpId INT IDENTITY PRIMARY KEY,
    PlayerId INT NOT NULL REFERENCES Players(PlayerId),
    CodeHash VARBINARY(64) NOT NULL,
    ExpiresAt DATETIME NOT NULL,
    IsUsed BIT NOT NULL DEFAULT 0,
    Attempts TINYINT NOT NULL DEFAULT 0
);
CREATE INDEX IX_OtpCodes_Player ON OtpCodes(PlayerId, OtpId DESC);
CREATE TABLE PlayerVehicles (
    PlayerVehicleId INT IDENTITY PRIMARY KEY,
    PlayerId INT NOT NULL REFERENCES Players(PlayerId),
    VehicleId INT NOT NULL REFERENCES Vehicles(VehicleId),
    UpgradeLevel INT NOT NULL DEFAULT 0,
    IsEquipped BIT NOT NULL DEFAULT 0,
    PurchasedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
    UNIQUE (PlayerId, VehicleId)
);
CREATE TABLE PlayerLevelProgress (
    ProgressId INT IDENTITY PRIMARY KEY,
    PlayerId INT NOT NULL REFERENCES Players(PlayerId),
    LevelId INT NOT NULL REFERENCES LadderLevels(LevelId),
    IsCompleted BIT NOT NULL DEFAULT 0,
    BestTimeMs INT NULL,
    BestScore INT NOT NULL DEFAULT 0,
    StarsEarned TINYINT NOT NULL DEFAULT 0,
    UNIQUE (PlayerId, LevelId)
);
CREATE TABLE CupStandings (
    StandingId INT IDENTITY PRIMARY KEY,
    PlayerId INT NOT NULL REFERENCES Players(PlayerId),
    CupId INT NOT NULL REFERENCES ChampionshipCups(CupId),
    TotalPoints INT NOT NULL DEFAULT 0,
    IsChampion BIT NOT NULL DEFAULT 0,
    UpdatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
    UNIQUE (PlayerId, CupId)
);

INSERT Tiers (TierName, TierOrder, MinPoints, SpeedMultiplier) VALUES
    (N'Rookie', 1, 0, 1), (N'Street Pro', 2, 500, 1.08),
    (N'Nitro Elite', 3, 1500, 1.16), (N'Apex Legend', 4, 3000, 1.25);
INSERT Tracks (TrackName, TrackLengthMeters, DifficultyRating) VALUES
    (N'Downtown Loop', 1500, 1), (N'Coastal Highway', 2000, 2), (N'Nitro Speedway', 2500, 4);
INSERT Vehicles (VehicleName, UnlockPriceCoins, TopSpeed, Handling, NitroCapacity) VALUES
    (N'Street Spark', 0, 140, 80, 100), (N'Turbo Falcon', 600, 165, 85, 120), (N'Vortex GT', 1500, 190, 90, 150);
INSERT ChampionshipCups (CupName, EntryFeeCoins, PrizeCoins, RequiredTierOrder, IsUnlockedByDefault) VALUES
    (N'City Starter Cup', 0, 500, 1, 1), (N'Highway Drift Cup', 200, 1200, 2, 0), (N'Grand Nitro Cup', 500, 3000, 3, 0);
INSERT LadderLevels (LevelNumber, LevelTitle, CupId, RequiredTierId, TargetScore, RewardCoins) VALUES
    (1, N'Downtown Warmup', 1, 1, 800, 150), (2, N'Harbor Dash', 1, 1, 1000, 200),
    (3, N'City Cup Finale', 1, 1, 1300, 350), (4, N'Sunset Expressway', 2, 2, 1500, 300),
    (5, N'Canyon Hairpins', 2, 2, 1800, 400), (6, N'Drift Cup Finale', 2, 2, 2200, 600),
    (7, N'Neon Overpass', 3, 3, 2500, 500), (8, N'Industrial Gauntlet', 3, 3, 2800, 650),
    (9, N'Storm Circuit', 3, 4, 3200, 800), (10, N'Nitro Rivals Crown', 3, 4, 4000, 1500);

COMMIT TRANSACTION;
