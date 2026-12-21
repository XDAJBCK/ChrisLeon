# CL Mitigation｜減傷監控

在衛月加入 [ChrisLeon 插件庫](https://raw.githubusercontent.com/XDAJBCK/ChrisLeon/main/repo.json)，搜尋 CL Mitigation。安裝後輸入 `/clmit` 切換視窗，亦可由插件設定重新開啟。不需 Omni Toolbox。

- 監控自己和小隊成員受到的敵方 NPC 技能。命中時記錄 HP、估算護盾、技能、目標狀態及已辨識的敵方減傷。滑鼠移到列上查看，點一下複製摘要。
- 時間從第一筆命中起算。最新紀錄在上，每頁 150 筆。輸入角色、職業或技能篩選。查看舊場時仍會記錄新一場，按「即時」返回。
- 1.1.0.2 按住滑鼠左鍵拖動收合箭頭，放開後記住位置。單擊還原主視窗，主視窗鎖定不影響箭頭拖動。
- 1.1.0.1 收合後只保留原按鈕位置的圓形向下箭頭。點箭頭還原視窗，鎖定時也可以使用。
- 1.1.0.0 預設啟用「登出時清除紀錄」。插件收到登出事件時清除即時紀錄、所有回放與本機回放檔，包括舊版回放。若想保留，請在登出前於齒輪設定取消勾選。當機、強制結束或先卸載插件可能無法收到登出事件。
- 預設以職業圖示顯示目標。按「目標」篩選成員。右上角依次為歷史與搜尋、收合、鎖定及設定。新紀錄顯示命中瞬間的狀態圖示及剩餘秒數，舊紀錄沿用文字。滑鼠停留可查看來源，零傷害事件另顯示判定資訊。
- 預設於登入期間保留 20 場，最多 100 場。每場最多 8,000 筆，超出時分批移除最早 500 筆。回放含角色名稱，存於本機插件設定目錄 fights.json，可在設定清除。不會上傳戰鬥資料。
- 熱鍵支援 F1–F12，可配 Ctrl、Alt 或 Shift，不會阻止遊戲原有按鍵功能。

## 數值限制

百分比依常用 100 級狀態及傷害類型以乘法估算。同 ID 只計一次。未知或特殊副本狀態、格擋、招架、無敵及護盾不計入百分比。0% 代表沒有識別到適用的百分比。護盾由比例推算。命中時可見的狀態與伺服器判定可能有時間差。無技能名時會按同一來源的持續傷害狀態文字推測 DOT，不保證涵蓋所有跳傷。尚未經遊戲內實測。

## 開發

依 [YouShu 的 MitigationMonitor](https://github.com/YouShux/OmniToolbox.TreePublic/tree/b31c78d89d5aed025ae7673acaefafb48e3714c3/Combat/MitigationMonitor) 功能與狀態資料重新實作。使用獨立的 Dalamud 事件、介面及本機回放格式，沒有包含 Omni 程式集。使用 .NET 10，於倉庫根目錄執行以下命令。

```powershell
dotnet build CLMitigation/src/CLMitigation.csproj -c Release -p:DalamudLibPath="C:\path\to\Dalamud"
dotnet run --project CLMitigation/tests -c Release
```
