Lila Bloom 1.1.0.3 · Dalamud API 15 · Windows x64
解壓縮至固定資料夾，保留 VoteNote.dll 和 VoteNote.json 在同一層。
/xlsettings → Experimental → Dev Plugin Locations → 加入 VoteNote.dll 完整路徑，按 + 並儲存。
/xlplugins → Dev Tools → Installed Dev Plugins → 啟用 Lila Bloom。
/vnote 開啟記錄及設定。預覽使用示例名字，沒有投票視窗時以畫面中心為基準。
僅顯示能對應到小隊成員的放棄副本發起人。沒有各人的表決、踢人投票或 MVP 資訊。
只保留本次登入最近 20 次，Echo 訊息仍可留在遊戲聊天記錄。避免與 XIVoteck 同時啟用造成重複提示。
參考 https://github.com/kuchris/XIVoteck 0.1.0.0 的事件欄位及視窗名稱。獨立實作，未在遊戲內驗證。遊戲更新後事件格式可能改變。
原始碼版使用 .NET 10 SDK，在專案目錄執行 dotnet build -c Release，必要時加 -p:DalamudLibPath=你的Dalamud開發庫目錄。
更新前先停用舊版，再覆蓋原資料夾中的 DLL 及 JSON。為沿用原設定，內部名稱仍是 VoteNote。
