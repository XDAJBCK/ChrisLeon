# ChrisLeon

FFXIV · Dalamud 插件庫

## 安裝

將以下網址貼到衛月設定的 **Experimental → Custom Plugin Repositories**，按 **＋** 並儲存。

```text
https://raw.githubusercontent.com/XDAJBCK/ChrisLeon/main/repo.json
```

在 `/xlplugins` 搜尋 **DMU Scale**，安裝後輸入 `/dmuscale` 開啟設定。

## DMU Scale · 絕妖星縮放

版本 1.2.0.0 · API 15 · Windows x64

在絕妖星亂舞及 AnoMech 對應練習場景調整本機模型大小，支援 P2 本體及分身、P3 雙王、場內黑洞及限時縮放。可獨立開關。不需要 ACT。請停用其他同類縮放功能，避免重複調整。

| 指令 | 操作 |
| --- | --- |
| `/dmuscale` | 開啟設定 |
| `/dmuscale test` | 查看狀態，不再額外減半 |
| `/dmuscale off` | 停用並嘗試還原 |
| `/dmuscale on` | 重新啟用 |

預設勾選「ACT 原值」。兩邊均採用絕對目標值，P2 本體 2、分身 1，P3 雙王 0.4 / 1.8，場內黑洞 0.3。關閉原值模式才會套用自訂比例。若先前關掉個別功能，可按「套用 ACT 預設」。

AnoMech 請選 Dancing Mad → P2 Forsaken 或 P3 Black Hole。P3「本色出演的我」優先跟 BAEE 讀條，未讀到時按本體 BAEC / BAED 估算。第 3.7 秒開始，4.2 至 5.2 秒由 20 漸縮至 4，8.5 至 9.5 秒回到 20，10 秒解除控制。使用實際經過時間，建議以正常速度練習。若練習模型數量為 0，請核對 AnoMech 版本和場景。

已通過離線規則測試，仍待遊戲內驗證。僅調整顯示，請以遊戲實際判定為準。第三方插件有帳號及穩定性風險。

[下載插件](./DMUScale-1.2.0.0.zip) · [原始碼及測試](./DMUScale-source.zip)

SHA-256 `1a5c1982bde9a526bf6c2f465f146921cc0053e16bedf0084e819d2297cca340`
