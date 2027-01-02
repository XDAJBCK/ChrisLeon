# CL Essentials • AGPL v3

Modified 2027-01-02 for a single Dalamud plugin. Original credits and per-module author attributes retained.

* [Caraxi / SimpleTweaksPlugin](https://github.com/Caraxi/SimpleTweaksPlugin/tree/d6a27f1acf7eb0da4a89459fe23960a9ded769fb) and contributors. Framework and selected tweaks. Modified selection, class registration, project, settings, commands, UI guards and gathering.
* [mirage / SlideGuide](https://github.com/exatrines/SlideGuide/tree/260791eebbebc2e25f84ac91675fcb092ad97482). Marker geometry and drawing adapted to the CL settings lifecycle.
* [Daily Routines / ModulesPublic](https://github.com/i0623/DailyRoutines.ModulesPublic/tree/a9bc4be98078f993788d5c64b8bfb13a62965120). AtmoOmen, Cindy-Master, Nukoooo, Veever, 逆光 and contributors. Selected quest, duty, item, companion and overlay functions adapted for international Dalamud. Original files in ports are excluded from compilation.
* 0.3 protocol references for the market snapshot, navigation IPC and sheet layouts: [Universalis](https://github.com/Universalis-FFXIV/Universalis/tree/4f0c08cf4517f9b649cc2762dad56d10893f4643), [vnavmesh](https://github.com/awgil/ffxiv_navmesh/tree/3db649f435de33443e37c7c06fd0c7cd0d8d42af), [EXDSchema](https://github.com/xivdev/EXDSchema/tree/bcf3aaf54e6d84f1a62656d5d1bb86efe7bc36cb) and [FFXIVClientStructs](https://github.com/aers/FFXIVClientStructs/tree/996502744f041bcdef47e3b57498bca4a8fe7518).
* UI node and event references: [WKSLottery](https://github.com/NightmareXIV/ECommons/blob/09ccbcc15df97cd6677d10b0c822c68c759f8593/ECommons/UIHelpers/AddonMasterImplementations/WKSLottery.cs), [fortune prompts](https://github.com/alizea1337/DalamudPlugins/blob/49596d979155729d5dcfe140d2f06f1c4707e9b6/plugins/Provenance/src/Modules/Cosmic/Run/FortuneDrawer.cs), [wheel event numbers](https://github.com/CensoredFFXIV/snd-scripts/blob/13c25c44ebb1b57c6f5e39ce87741faef8ce9802/Cosmic%20Fortunes.lua), [Bank](https://github.com/KingPille/ZizDailyRoutines/blob/e83bb17bee921e2dda0089208de163f57c8fe807/src/OmenTools/OmenTools.Interop.Game.AddonEvent/AddonBankEvent.cs). Retainer, salvage, submarine and party finder behavior also draws on the credited DR sources under ports.
* 0.5.0.1 retainer UI references include [ECommons list fields](https://github.com/NightmareXIV/ECommons/tree/09ccbcc15df97cd6677d10b0c822c68c759f8593/ECommons/UIHelpers/AtkReaderImplementations) and [AutoRetainer venture sequence](https://github.com/PunishXIV/AutoRetainer/tree/a1665775f607b886a282d39df9b8663f0e508b4b/AutoRetainer/Scheduler). Neither plugin is required.
* 0.5 references for behavior and game interfaces include [SkipCutscene](https://github.com/a08381/Dalamud.SkipCutscene/tree/9235e94c819dbae8d1f65e31030a1b440f20610e), the cutscene and interaction files under ports, [AutoRetainer](https://github.com/PunishXIV/AutoRetainer/tree/a1665775f607b886a282d39df9b8663f0e508b4b), [visland workshop events](https://github.com/awgil/ffxiv_visland/blob/49b1b3e1c07ba250fd9678a7c20e9732496b6bc1/ffxiv_visland/Workshop/WorkshopUtils.cs), [Glamaholic dye handling](https://github.com/caitlyn-gg/Glamaholic/blob/7ba1ae37416b30252c89cdcd019a3cf2f5b87e88/Glamaholic/GameFunctions.cs), [Item Vendor Location](https://github.com/electr0sheep/ItemVendorLocation/tree/3b16124dc150654137c68c030227e11852922784) and [FFLogsViewer](https://github.com/Aireil/FFLogsViewer/blob/50b2e26a9997b5f0b848c2bcf998ce55005bf6d1/FFLogsViewer/FFLogsClient.cs). The CL dashboard, fleet solver, group file sync, UI, data aggregation, ranking queries and local roster views were developed within this project. No third-party API credentials or other plugin DLLs are bundled.
* 0.4 interface notes: [companion command IDs](https://github.com/PunishXIV/PandorasBox/blob/5229982139a9359d9476433b632ca301aeb72d2a/PandorasBox/Features/Actions/AutoChocoboStance.cs), [field instance identifier layout](https://github.com/KanoNoUta/BOCCHI/blob/c7904aae038e9a524679cfd956c8e542bce1d75b/BOCCHI/Modules/CeCrowdsource/CeZoneServerId.cs), and FFXIVClientStructs (above). Market, retainer and furnishing behavior references the DR sources kept in ports. Server compatibility has not been tested.
* Self repair also draws on CL Merchant (XDAJBCK).
* [Corresponding source and build instructions](https://raw.githubusercontent.com/XDAJBCK/ChrisLeon/main/CLEssentials/releases/CLEssentials-0.5.0.1-source.zip) for this release. Keep the license and provide corresponding source to recipients when distributing.

* Field definitions adapted from [FFXIVClientStructs.Expansion](https://github.com/YouShux/FFXIVClientStructs.Expansion/tree/a05f8e1a7671f14fcb29c61e25ffe8f9dd020337). Additional command IDs from [OmenTools](https://github.com/i0623/OmenTools/tree/e443fa3dad1049f8d3e0380a86a436e57f5d28fe).

MIT License

Copyright (c) 2021-2023 aers

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.

