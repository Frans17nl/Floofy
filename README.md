# Floofy

Cozy roleplay-plugin voor Final Fantasy XIV (Dalamud). **18+.** Een fork van Slappy & Grabby van CandyApple, onder GPL-3.0.

## Installeren

Voeg in `/xlsettings` → Experimental → Custom Plugin Repositories deze link toe (vul je eigen naam in):

    https://github.com/GEBRUIKERSNAAM/Floofy/releases/latest/download/repo.json

Installeer daarna Floofy via `/xlplugins`. Zet Slappy & Grabby uit.

- `/floofy`: instellingen
- `/together`: samen zitten, knuffelen, dansen en meer

Voor het uitlijnen in Together is SimpleHeels nodig.

## Zelf bouwen

Nodig: Windows, Git, .NET 10 SDK en XIVLauncher met Dalamud.

    .\setup-dependencies.ps1
    dotnet build source/Floofy.csproj -c Release -p:Platform=x64

## Nieuwe versie uitbrengen

1. Verhoog het versienummer in `source/Floofy.csproj` (`Version`) en `source/Floofy.json` (`AssemblyVersion`).
2. Commit en push.
3. Maak een tag en push die: `git tag v0.2.0` en `git push origin v0.2.0`.

GitHub Actions bouwt dan en maakt de release met `latest.zip` en `repo.json`.

## Sync

Floofy gebruikt standaard de sync-server van Slappy & Grabby. Een eigen server kun je in de instellingen invullen.

## Licentie en herkomst

GPL-3.0, zie `LICENSE`. Gebaseerd op [SlappyGrabby](https://github.com/CandyAppleUwU/SlappyGrabby).
Geluiden, leash-bestanden en props komen uit de release daarvan.
Gebruikt [Aftertouch](https://github.com/AdysonLN/Aftertouch) en [AnatomyPhysicsPosingEngine](https://github.com/link-0402/AnatomyPhysicsPosingEngine).
