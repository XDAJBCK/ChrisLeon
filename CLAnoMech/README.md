<img src="icon.png" width="96" alt="CL Anomech">

# CL Anomech 0.6.0.1

A community fork of [AnoMech by Anomek](https://github.com/anomek/AnoMech/tree/982f04891f23c5cc6e463e28dcc5dce85c0486dd). This version refines the 1211 strategy to The Epic of Alexander's first intermission. Existing 1256 sessions keep their strategy index.

## Install

Add this custom repository in Dalamud and install **CL Anomech**. Requires API 15 and Dalamud 15.0.3.5 or later within that API. Load only one copy of the simulator at a time.

```text
https://raw.githubusercontent.com/XDAJBCK/ChrisLeon/main/CLAnoMech/repo.json
```

## Practice

In an inn, run `/clano` or `/clanomech`. Choose **The Epic of Alexander → I1 → Limit Cut → Strategy → 1211**. Set your number and the opening Hawk Blaster axis or leave them random. The host selects the strategy in multiplayer. Use the same build on every client.

1211 以北西至東範圍內的首炸為起點。南北取北，東北西南取東北，東西取東，西北東南取西北。沿燈圈順時針跑，依次前進 1、2、1、1 格，輪到自己才分開站。兩人記得開防擊退。

- ①③⑤⑦　稍微越過分界線，靠近外牆面向場外，等扇形判定後沿外側追隊。
- ②④⑧　內圈、分界線後方。
- ⑥　先在線後，等前方外圈爆炸判定完再跨線一步。處理完沿弧線走，避開最後的場中爆炸。

The 1211 bots use a 19.35-unit outer radius in a 20-unit arena, with an inner radius of 11.4. These are simulator targets, not measured game landmarks. The user's own movement stays manual. The 1256 strategy is unchanged.

| 號碼 | 停位用的外圈爆炸序號（不計中央） | 包括中央的總序號 |
| --- | --- | --- |
| ①② | 2 | 2 |
| ③④ | 4 | 4 |
| ⑤⑥ | 6 | 7 |
| ⑦⑧ | 7 | 8 |

[Strategy overview](https://ffxiv.tuufless.com/elemental/tea/02a_limit_cut/) · [Japanese guide](https://jp.finalfantasyxiv.com/lodestone/character/14769220/blog/4297180/)

## Build and verification

[Plugin package](releases/CLAnoMech-0.6.0.1.zip) · [Corresponding source including tests](src/CLAnoMech-0.6.0.1-source.zip) · [AGPL-3.0-or-later](LICENSE.md)

Extract the source archive. With the .NET 10 SDK and Dalamud development files available, run `dotnet build AnoMech/CLAnoMech.csproj -c Release`. The CL changes cover the plugin identity, commands, strategy registration, bot paths and tests. The original project documentation and credits are included.

The headless simulation passed 64 cases across both strategies, all four starting axes and eight assigned numbers for the regen healer. The 1211 tests also measure the opening position, pair positions and facing, and the extra step for number 6. Another 32 partial runs check odd bait positions at radii 19 and 19.75 with small facing offsets through the sword hit. In-game controls, graphics and multiplayer have not been tested.

