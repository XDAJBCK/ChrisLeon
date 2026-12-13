# ChrisLeon

FFXIV · Dalamud 插件庫

## 安裝

將以下網址貼到衛月設定的 **Experimental → Custom Plugin Repositories**，按 **＋** 並儲存。

```text
https://raw.githubusercontent.com/XDAJBCK/ChrisLeon/main/repo.json
```

在 `/xlplugins` 搜尋 **DMU Scale**，安裝後輸入 `/dmuscale` 開啟設定。

## DMU Scale · 絕妖星縮放

版本 1.1.0.0 · API 15 · Windows x64

在絕妖星亂舞及 AnoMech 對應練習場景調整本機模型大小，支援 P2 本體及分身、P3 雙王、場內黑洞及限時縮放。可獨立開關。不需要 ACT。請停用其他同類縮放功能，避免重複調整。

| 指令 | 操作 |
| --- | --- |
| `/dmuscale` | 開啟設定 |
| `/dmuscale test` | AnoMech 限定，將支援的練習模型暫時調至一般顯示大小的一半，10 秒後回復一般設定 |
| `/dmuscale off` | 停用並嘗試還原 |
| `/dmuscale on` | 重新啟用 |

在 AnoMech 選 Dancing Mad → P2 Forsaken，開始練習並等王出現後再測試。若練習模型數量為 0，請核對 AnoMech 版本和場景。

已通過離線規則測試，仍待遊戲內驗證。僅調整顯示，請以遊戲實際判定為準。第三方插件有帳號及穩定性風險。

[下載插件](./DMUScale-1.1.0.0.zip) · [原始碼及測試](./DMUScale-source.zip)

SHA-256 `c79f3a29febf7dac16751557fde2f29c9fed4f8fbb02cb4e6329288ca4f8ab1d`
