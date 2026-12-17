# Portrait Studio

輸入 /portraitstudio 開啟。首次收藏請先在設定選擇資料夾。打開路人銘牌後在 Adventurer Plate 按儲存至收藏庫。Duty Portraits 暫存最近 100 張其他隊員的肖像，選取後按儲存才永久收藏。清除暫存、登出或卸載插件不會清除收藏。

打開遊戲原生的肖像編輯器，在收藏庫選擇一筆紀錄，按「套用」或「套用並編輯」。可展開「選擇套用項目」。數值欄支援拖曳、直接輸入後按 Enter、左右箭頭及長按。整數欄位以 1 為單位。時間軸可播放、暫停、逐幀或拖動。點選目前幀數可直接輸入小數並按 Enter。動作幀使用 Portrait Helper 的 30 fps 時間軸換算方式，能讀到動作長度時顯示。調整完後自行在遊戲內儲存。

收藏索引及 images 目錄保存在所選位置。更換位置會複製現有紀錄及預覽圖。舊資料夾會保留。備份包含圖片，設定頁顯示實際路徑。每次寫入先 flush 暫存檔，再在同一目錄原子替換，保留上一版 metadata。在兩台電腦間搬遷，可將備份檔放入另一台的同名位置，然後按還原。截到的縮圖是遊戲角色預覽材質，遊戲另外繪製的外框與裝飾以資料欄位保存。

## Build and test

Install .NET SDK 10 and the stable Dalamud API 15 developer files. Set the MSBuild property `DalamudLibPath` to the directory containing Dalamud.dll, FFXIVClientStructs.dll and their adjacent assemblies. Windows defaults to the XIVLauncher dev folder.

```sh
dotnet build src/PortraitStudio.csproj -c Release -p:DalamudLibPath=/path/to/dalamud
dotnet run --project tests/Tests.csproj -p:DalamudLibPath=/path/to/dalamud
```

Package PortraitStudio.dll, PortraitStudio.deps.json, PortraitStudio.json, LICENSE and NOTICE at the root of the release ZIP. No game files or Dalamud binaries are redistributed. See NOTICE for upstream revisions and credits.

## In-game acceptance

1. Install from the ChrisLeon repository and open all four tabs. Check the alias and plate button with the original plugins also installed.
2. Display the party portraits in a duty and open another player's plate in town. Check the name, thumbnail, frame and decoration in each capture.
3. Save one portrait, clear both caches and verify only the saved portrait was added. Re-capture and save a portrait, rename it, add a tag and favorite it. Reload the plugin, switch character, restart the game and check all metadata and images.
4. In the native editor, apply a whole preset, then camera only. Confirm the current preview, untouched fields, undo and per-field reset. Close without saving and check the original gearset.
5. Type a value followed by Enter. Check play, pause, both arrows, the slider and decimal frame input. Verify each value against the preview and check frame stepping on a non-idle pose.
6. Try a locked background or incompatible job pose. Check that the editor reports it and the current portrait remains usable. Test backup and restore, and repeat the persistence check after a Dalamud installer update.
