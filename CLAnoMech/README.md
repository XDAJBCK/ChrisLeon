<img src="icon.png" width="96" alt="CL Anomech">

# CL Anomech 0.6.0.0

A community fork of [AnoMech by Anomek](https://github.com/anomek/AnoMech/tree/982f04891f23c5cc6e463e28dcc5dce85c0486dd). This version adds the 1211 strategy to The Epic of Alexander's first intermission. Existing 1256 sessions keep their strategy index.

## Install

Add this custom repository in Dalamud and install **CL Anomech**. Requires API 15 and Dalamud 15.0.3.5 or later within that API. Load only one copy of the simulator at a time.

```text
https://raw.githubusercontent.com/XDAJBCK/ChrisLeon/main/CLAnoMech/repo.json
```

## Practice

In an inn, run `/clano` or `/clanomech`. Choose **The Epic of Alexander → I1 → Limit Cut → Strategy → 1211**. Set your number and the opening Hawk Blaster axis or leave them random. The host selects the strategy in multiplayer. Use the same build on every client.

全隊由北半場第一炸起跑，東西開局取西。順時針跟炸，按下表停在剛炸過的位置。奇數站外側面向場外，偶數在內側略為靠後，兩人記得開防擊退。處理完再追隊，最後一次中央爆炸結束前不要切入中央。

| 號碼 | 停位用的外圈爆炸序號（不計中央） | 包括中央的總序號 |
| --- | --- | --- |
| ①② | 2 | 2 |
| ③④ | 4 | 4 |
| ⑤⑥ | 6 | 7 |
| ⑦⑧ | 7 | 8 |

[Strategy overview](https://ffxiv.tuufless.com/elemental/tea/02a_limit_cut/) · [Japanese guide](https://jp.finalfantasyxiv.com/lodestone/character/14769220/blog/4297180/)

## Build and verification

[Plugin package](releases/CLAnoMech-0.6.0.0.zip) · [Corresponding source including tests](src/CLAnoMech-0.6.0.0-source.zip) · [AGPL-3.0-or-later](LICENSE.md)

Extract the source archive. With the .NET 10 SDK and Dalamud development files available, run `dotnet build AnoMech/CLAnoMech.csproj -c Release`. The CL changes cover the plugin identity, commands, strategy registration, bot paths and tests. The original project documentation and credits are included.

The headless simulation passed 64 cases across both strategies, all four starting axes and eight assigned numbers for the regen healer. The tests drive bots. In-game controls, graphics and multiplayer have not been tested.
