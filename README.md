# Nitro Rivals

Nitro Rivals is a Windows arcade racing game. The .NET 8 WinForms game uses SQL Server 2022 or later for accounts, garage inventory, progression and race results.

## Set up the game

1. Install the .NET 8 Desktop Runtime to play a compiled build. Install the .NET SDK if you want to build from source.
2. For a fresh install, create an empty database named `NitroRivalsDB` in SQL Server, then run the scripts below in order against that database. For an existing Nitro Rivals database, run scripts 02 and 03 only. Script 03 preserves existing cars and copies each legacy upgrade level into the three independently upgradeable parts.
3. For signup and verification emails, copy `appsettings.example.json` to `appsettings.json` in the project directory. Fill in the SMTP settings and keep this local file out of Git.
4. Open `NitroRivals.csproj` in Visual Studio or run `dotnet run` from the project directory. The default connection uses Windows authentication against `localhost`. Set `NITRO_RIVALS_SQL_CONNECTION` to use another SQL instance or database.

Run the installation scripts from PowerShell with SQLCMD, or open them in SSMS with the game database selected.

```powershell
sqlcmd -S localhost -E -C -b -d NitroRivalsDB -i Database/01_schema.sql
sqlcmd -S localhost -E -C -b -d NitroRivalsDB -i Database/02_auth_procedures.sql
sqlcmd -S localhost -E -C -b -d NitroRivalsDB -i Database/03_race_progress.sql
```

For initial admin setup or to rotate an existing admin password, set the process environment variable `NITRO_RIVALS_ADMIN_PASSWORD` to a password of at least 12 characters and run `dotnet run -- --set-admin-password`. This creates or updates the `admin` account. Clear the variable afterwards. Player accounts use the normal signup screen.

## Race controls

| Key | Action |
| --- | --- |
| Left / Right | Change lane |
| Up / Down | Accelerate / brake |
| Space | Use nitro |
| P / Esc | Pause or resume |
| Q while paused | Leave race |
| F11 | Toggle full screen |

Time Trial saves a personal best for each track. The HUD compares your elapsed time with the average pace of that record. Cup rounds run across the available tracks and award the championship prize once after three rounds if you score at least 100 cup points.
