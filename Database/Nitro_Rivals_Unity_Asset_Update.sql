-- Nitro Rivals 3D update: link database records to Unity assets
USE [YourDatabaseName];   -- Change this to your real database name
GO

-- Cars: which 3D car prefab to spawn
IF COL_LENGTH('dbo.Cars', 'PrefabName') IS NULL
    ALTER TABLE dbo.Cars
    ADD PrefabName NVARCHAR(100) NOT NULL
        CONSTRAINT DF_Cars_PrefabName DEFAULT ('');
GO

-- Tracks: which Unity scene to load
IF COL_LENGTH('dbo.Tracks', 'SceneName') IS NULL
    ALTER TABLE dbo.Tracks
    ADD SceneName NVARCHAR(100) NOT NULL
        CONSTRAINT DF_Tracks_SceneName DEFAULT ('');
GO

-- Fill in starting names from the existing model/track names
UPDATE dbo.Cars
SET PrefabName = 'Car_' + REPLACE(ModelName, ' ', '')
WHERE PrefabName = '';

UPDATE dbo.Tracks
SET SceneName = 'Track_' + REPLACE(TrackName, ' ', '')
WHERE SceneName = '';
GO

-- Check the result
SELECT CarId, ModelName, PrefabName FROM dbo.Cars;
SELECT TrackId, TrackName, SceneName FROM dbo.Tracks;
GO
