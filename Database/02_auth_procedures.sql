-- Run on the game database.
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

CREATE OR ALTER PROCEDURE dbo.sp_RegisterPlayer
    @Username NVARCHAR(50), @Email NVARCHAR(100),
    @PwdHash VARBINARY(64), @PwdSalt VARBINARY(32), @OtpHash VARBINARY(64)
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    SET ARITHABORT ON;
    BEGIN TRANSACTION;
    IF EXISTS (SELECT 1 FROM Players WITH (UPDLOCK, HOLDLOCK) WHERE Username = @Username)
        THROW 50001, 'This username is already in use.', 1;
    IF EXISTS (SELECT 1 FROM Players WITH (UPDLOCK, HOLDLOCK) WHERE Email = @Email)
        THROW 50002, 'This email is already in use.', 1;

    INSERT Players (Username, Email, PwdHash, PwdSalt)
    VALUES (@Username, @Email, @PwdHash, @PwdSalt);
    DECLARE @PlayerId INT = SCOPE_IDENTITY();
    INSERT OtpCodes (PlayerId, CodeHash, ExpiresAt)
    VALUES (@PlayerId, @OtpHash, DATEADD(MINUTE, 5, GETDATE()));
    COMMIT TRANSACTION;
    SELECT @PlayerId;
END;
GO

CREATE OR ALTER PROCEDURE dbo.sp_VerifyOtp
    @PlayerId INT,
    @OtpHash  VARBINARY(64)
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    BEGIN TRANSACTION;
    IF NOT EXISTS (SELECT 1 FROM Players WITH (UPDLOCK) WHERE PlayerId = @PlayerId)
        THROW 50014, 'Player not found.', 1;
    IF EXISTS (SELECT 1 FROM Players WHERE PlayerId = @PlayerId AND IsVerified = 1)
        THROW 50015, 'Account is already verified.', 1;

    DECLARE @OtpId INT, @Stored VARBINARY(64), @Expires DATETIME, @Attempts TINYINT;

    SELECT TOP 1 @OtpId = OtpId, @Stored = CodeHash,
                 @Expires = ExpiresAt, @Attempts = Attempts
    FROM OtpCodes
    WHERE PlayerId = @PlayerId AND IsUsed = 0
    ORDER BY OtpId DESC;

    IF @OtpId IS NULL        THROW 50010, 'No active code. Please request a new one.', 1;
    IF @Expires < GETDATE()  THROW 50011, 'This code has expired. Please request a new one.', 1;
    IF @Attempts >= 3        THROW 50012, 'Too many wrong attempts. Please request a new code.', 1;

    IF @Stored <> @OtpHash
    BEGIN
        UPDATE OtpCodes SET Attempts = Attempts + 1 WHERE OtpId = @OtpId;
        COMMIT TRANSACTION;

        -- 3rd wrong attempt: block immediately
        IF @Attempts + 1 >= 3
            THROW 50012, 'Too many wrong attempts. Please request a new code.', 1;

        DECLARE @Left INT = 3 - (@Attempts + 1);
        DECLARE @Msg NVARCHAR(100) = CONCAT('Incorrect code. ', @Left,
            CASE WHEN @Left = 1 THEN ' attempt left.' ELSE ' attempts left.' END);
        THROW 50013, @Msg, 1;
    END

        UPDATE OtpCodes SET IsUsed = 1 WHERE OtpId = @OtpId;

    UPDATE Players SET IsVerified = 1, Coins = Coins + 500,
        CurrentTierId = COALESCE(CurrentTierId, (SELECT TOP 1 TierId FROM Tiers ORDER BY TierOrder))
        WHERE PlayerId = @PlayerId;

    DECLARE @StarterCarId INT = (SELECT TOP 1 VehicleId FROM Vehicles WHERE UnlockPriceCoins = 0 ORDER BY VehicleId);
    IF @StarterCarId IS NOT NULL AND NOT EXISTS (SELECT 1 FROM PlayerVehicles WHERE PlayerId = @PlayerId)
        INSERT INTO PlayerVehicles (PlayerId, VehicleId, UpgradeLevel, IsEquipped)
        VALUES (@PlayerId, @StarterCarId, 0, 1);

    COMMIT TRANSACTION;
END;
GO

CREATE OR ALTER PROCEDURE dbo.sp_ResendOtp
    @PlayerId INT,
    @OtpHash  VARBINARY(64)
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    BEGIN TRANSACTION;
    IF NOT EXISTS (SELECT 1 FROM Players WITH (UPDLOCK) WHERE PlayerId = @PlayerId)
        THROW 50014, 'Player not found.', 1;
    IF EXISTS (SELECT 1 FROM Players WHERE PlayerId = @PlayerId AND IsVerified = 1)
        THROW 50015, 'Account is already verified.', 1;

        UPDATE OtpCodes SET IsUsed = 1 WHERE PlayerId = @PlayerId AND IsUsed = 0;
        INSERT INTO OtpCodes (PlayerId, CodeHash, ExpiresAt)
        VALUES (@PlayerId, @OtpHash, DATEADD(MINUTE, 5, GETDATE()));
    COMMIT TRANSACTION;
END;
GO

CREATE OR ALTER PROCEDURE dbo.sp_GetPlayerLogin @Username NVARCHAR(50)
AS
BEGIN
    SET NOCOUNT ON;
    SELECT PlayerId, Username, Email, PwdHash, PwdSalt, IsVerified, Coins
    FROM Players WHERE Username = @Username AND PwdHash IS NOT NULL AND PwdSalt IS NOT NULL;
END;
GO

CREATE OR ALTER PROCEDURE dbo.sp_GetAdminLogin @Username NVARCHAR(50)
AS
BEGIN
    SET NOCOUNT ON;
    SELECT AdminId, Username, PwdHash, PwdSalt
    FROM Admins WHERE Username = @Username AND PwdHash <> 0x00;
END;
GO
