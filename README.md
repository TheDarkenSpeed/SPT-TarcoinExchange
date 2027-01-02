# Tarcoin Exchange Main 3.0.0

Buy physical TarCoins from Mechanic at loyalty level 1 with RUB, USD or EUR. The Expansions Hub spends coins from your stash and nested containers, smallest stacks first. Coins stay out of raids. Use `spt tc` in Commando chat to check prices and balances.

## Prestige transfers in 3.0.0

You can now select physical TarCoin stacks at Prestige 1, just as at later levels. Place the stacks you want to keep in the transfer grid before confirming. After prestige, claim them from the system message into your stash. Unselected stacks are not automatically carried over. Raid restrictions still apply. Back up your profile before confirming prestige.

## Language

The default "Language": "auto" in rates.json uses client locale requests. Russian clients get Russian messages. English is the fallback for other or unknown languages. In auto mode the shared command help is bilingual.
Use "en" or "ru" to set a server default. Restart the server after editing. Existing configuration files without Language use auto.
Send spt tc en or spt tc ru to Commando to override the default for your profile until server restart. Send spt tc auto to clear the override.

## 🎬 Video Showcase

See Tarcoin Exchange in action!

▶️ [Watch on YouTube](https://youtu.be/PAPgypaoC8s)

## Purchase limits

The server verifies TarCoin payments at Mechanic and on the flea market. Each purchase is limited to 100,000 TC or 2 billion payment units, whichever limit is reached first. If rejected, refresh the offer and try a smaller quantity. To upgrade from 2.1.x, stop SPT, replace TarcoinExchange.dll and keep rates.json.

## Installation

Back up your profiles and stop SPT. Extract the release ZIP into the SPT root containing SPT_Runtime. The DLL and rates.json belong in `SPT_Runtime/user/mods/TarcoinExchange`. Remove Lite or older copies. No client plugin is required.

Existing digital funds convert to stacks of up to 100,000 on profile load. If the stash fills, free up slots and log in again. To roll back, restore both the old mod and its matching profile backup.

## Configuration and limitations

Edit rates.json and restart the server. Base prices are 10,000 RUB, 100 USD and 90 EUR per TC. Hours sets the interval (1–720, default 24, aligned to UTC). Percent sets maximum variation (0–80, default 15). Set it to zero for fixed rates. Dynamic price changes have been observed in game.

After a purchase the next inventory response carries stack updates. If counts look stale, move an unrelated item. Restart the client if the discrepancy persists. Avoid repeating the purchase. Designed for local SPT 5.0.x. Fika compatibility is unverified.

## Build and test

Install the .NET 10 SDK. From the repository root run

```sh
dotnet build source/TarcoinExchange.csproj -c Release
dotnet run --project tests/Check.csproj -c Release
```

Copy only source/bin/Release/net10.0/TarcoinExchange.dll and rates.json into the mod directory. SPT supplies the runtime dependencies. The test harness simulates profile data, inventory placement and server responses. It does not start the game.

## Credits

Dima designed and playtested the mod. OpenAI Codex generated the implementation with feedback from those tests. The project uses SPTushonka.Server.Core 5.0.0 and HarmonyX 2.16.1. No third-party DLLs are bundled. See LICENSE for the MIT license.
