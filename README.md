# ChrisLeon

FFXIV · Dalamud 插件庫

## 安裝

將以下網址貼到衛月設定的 **Experimental → Custom Plugin Repositories**，按 **＋** 並儲存。

```text
https://raw.githubusercontent.com/XDAJBCK/ChrisLeon/main/repo.json
```

在 `/xlplugins` 搜尋 **DMU Scale**，安裝後輸入 `/dmuscale` 開啟設定。

## DMU Scale · 絕妖星縮放

版本 1.3.0.0 · API 15 · Windows x64

在絕妖星亂舞及 AnoMech 對應練習場景調整本機模型大小，支援 P2 本體及分身、P3 雙王、場內黑洞及限時縮放。可獨立開關。不需要 ACT。請停用其他同類縮放功能，避免重複調整。

| 指令 | 操作 |
| --- | --- |
| `/dmuscale` | 開啟設定 |
| `/dmuscale test` | 查看狀態，不再額外減半 |
| `/dmuscale off` | 停用並嘗試還原 |
| `/dmuscale on` | 重新啟用 |

### P3 雙王

在 `/dmuscale` 分別拖動 Chaos 和 Exdeath，範圍 25% 至 250%。兩條滑桿預設 125%，Chaos 為 0.50，Exdeath 為 2.25。100% 代表 ACT 原值 0.40 和 1.80。「雙王 ACT 原值 100%」只重設兩隻王。兩條滑桿共用於 DMU 和 AnoMech，獨立於 P2 及黑洞設定。

P2 本體 2、分身 1、場內黑洞 0.3。取消「P2 及黑洞使用 ACT 原值」後可以自訂這三項共用的比例。

AnoMech 請選 Dancing Mad → P2 Forsaken 或 P3 Black Hole。P3「本色出演的我」優先跟 BAEE 讀條，未讀到時按本體 BAEC / BAED 估算。第 3.7 秒開始，4.2 至 5.2 秒由 20 漸縮至 4，8.5 至 9.5 秒回到 20，10 秒解除控制。使用實際經過時間，建議以正常速度練習。若練習模型數量為 0，請核對 AnoMech 版本和場景。

已通過離線規則測試，仍待遊戲內驗證。僅調整顯示，請以遊戲實際判定為準。第三方插件有帳號及穩定性風險。

[下載插件](./DMUScale-1.3.0.0.zip) · [原始碼及測試](./DMUScale-source.zip)

SHA-256 `4bca8645d161fb8e89a2d16f866b5daff021f7b37194aa326d8266a73279959a`
