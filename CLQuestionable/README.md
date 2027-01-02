# CL Questionable

CL5 · 16.1.0.15 · Dalamud API 15 · 2027-01-03

CL Questionable 是 [Questionable 16.1.0.12](https://github.com/PunishXIV/Questionable/tree/8f8e3f5dd137be6fbcc430b355ad66f77821686d) 的非官方分支。CL 版改用 BossMod Reborn 控制移動，支援 Rotation Solver Reborn 出招，並調整交任後的職業任務排序及本地圖示。已通過離線測試，尚未在遊戲內驗證。

CL4 修正衛月已安裝列表的圖示，並同步安裝包及插件庫的簡介與專案連結。

CL5 新增「職任一條龍」。切換到目標職業後，在 /qst 主視窗按「職任一條龍」或輸入 /qst jobs。優先續做已接的職任，否則自動接取可做的職任。交任後繼續同一職業，沒有可做的職任就停止。這次執行不跟隨優先清單，也不會改動原有設定。輸入 /qst stop 可停止。

## 安裝

1. 先停用原版 Questionable、原版 Boss Mod 及手動載入的 CL Questionable 開發版，避免指令或 IPC 衝突。
2. 在 Dalamud 自訂插件庫加入 [ChrisLeon 插件庫](https://raw.githubusercontent.com/XDAJBCK/ChrisLeon/main/repo.json)，搜尋 CL Questionable。
3. 啟用 MappingTheRealm 2.0+、TextAdvance、BossMod Reborn 和 Rotation Solver Reborn。CL5 依照 Reborn 7.5.8.39 與 RSR 7.5.8.36 的接口開發。
4. 在 `/qst config` 的 Basics 選擇 BossMod Reborn + RSR。首次測試請取消 Reborn 已選取的 AI 預設、關閉 AI 跟隨，並把 RSR 設為 Off。保留插件啟用，由 CL 在戰鬥時啟動。
5. 輸入 `/qst start` 開始、`/qst stop` 停止、`/qst journal` 查看支援的任務。

## 單人任務戰鬥

在 `/qst config` → Quest battles 開啟「使用 BossMod Reborn + RSR 執行任務戰鬥」。更新會保留原本的開關、失敗重試及個別任務設定。即使野外戰鬥選用其他模式，單人任務戰鬥仍需 Reborn 和 RSR。

頁面會檢查插件介面及預設衝突。分頁數字表示已啟用的任務戰鬥數。每行的 R+ 表示已在目前載入的 Reborn 查到對應區域模組，R- 表示未找到，R? 表示無法讀取清單。模組是否實際載入還受 Reborn 的最低成熟度設定等因素影響。部分戰鬥、互動及劇情角色操作可能需要手動完成。

## 只做當前職業任務

在 Questing → Optional quests 開啟 CL | Class/job quests only。自動選任務會在沒有可執行的職任時停止。手動指定的優先清單會先執行，請先檢查 `/qst priority`。要恢復主線請關閉這個選項。

## 下載與授權

- [安裝包](releases/CLQuestionable-16.1.0.15-CL5.zip)
- [對應源碼、編譯說明及離線測試結果](src/CLQuestionable-16.1.0.15-CL5-source.zip)
- [GNU AGPL v3](LICENSE)

原作者為 Liza Carvelli 及 Puni.sh Quest Squad 等上游貢獻者。CL 修改由 ChrisLeon 發佈。原有版權和第三方授權聲明見源碼包。CL 版問題請在本庫回報。
