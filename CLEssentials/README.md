# CL Essentials 0.5.0.1

![CL Essentials](icon.png)



國際服 Dalamud API 15 公開測試版。輸入 `/cless` 設定。首次使用請先關閉原插件同類功能，再逐項啟用。尚未進遊戲實測。不要同時開兩套自動出發、修理、肖像確認、投票、巨集或相同 HUD 改動。

按截圖對照 105 項 DR 功能，包括首批 27 項、69 項改寫和 9 項自寫對應，其中 61 和 100 共用 ChatShield，81 在現有音效功能上擴充。這些數字表示對照範圍，未代表功能完全等同。後兩批的註冊清單見 [migration.json](migration.json)。

**測試注意**　房屋擺放會暫時修改客戶端記憶體，未驗證版本相容性，建議保持關閉。儲物、交付、裝備領取、排程及潛水艇都可能改動遊戲資料，先以可消耗物品測試。啟用特定自動化前請檢查其他插件的操作範圍。

## 安裝與測試

在衛月自訂插件庫加入 https://raw.githubusercontent.com/XDAJBCK/ChrisLeon/main/repo.json ，搜尋 CL Essentials。若已手動載入開發版，先停用開發版。

[對應源碼](https://raw.githubusercontent.com/XDAJBCK/ChrisLeon/main/CLEssentials/releases/CLEssentials-0.5.0.1-source.zip) · [安裝包](releases/CLEssentials-0.5.0.1.zip)



- Slide Guide 整合至同一設定頁。預設 500 ms，可設顏色、寬度和額外高度。提示時間只供估算。
- 目標詠唱倒數初始值為右下角、偏移 (0, 6)、20 px，焦點關閉。
- 推薦視窗和實際投票分開。可設定優先姓名，預設開啟隨機候補。陸行鳥會消耗野菜，自修會消耗暗物質。
- 照之前的範圍排除死宮介面。未匯入其他插件的私人設定。

## 0.5.0.1 僱員收派

在 `/cless` 啟用「CL • 僱員探索與金額」。選擇「此角色開鈴後自動收取並原樣再派遣」，也可在僱員列表側窗設定。每個角色預設關閉。啟用後手動開啟傳喚鈴，待名單載入便會嘗試處理一輪。只處理已完成的探索，重派會消耗探險幣。不會自行前往傳喚鈴或安排閒置僱員。請關閉其他插件的自動收派。

入列及點選前都要符合僱員可用、有 ID、名單行啟用、行名完全相符四個條件。失效或資料未齊的行直接跳過，不嘗試點開驗證。使用重新派遣按鈕前檢查是否為召回畫面，派遣後核對原任務與新結束時間。遇到未知對話、切換角色、按鈕未就緒逾時或探險幣不足，可檢查遊戲畫面並以「停止僱員隊列」中止後續操作。已送出的操作無法撤回。未實測遊戲介面及失效僱員帳號。

## 0.5 使用指南

原有模組直接擴充。無需安裝 DR，亦沒有新增第二個市場、滑步條、黑名單或 FF Logs 右鍵選單。請先在 `/cless` 啟用相應模組，再使用指令。若曾經同時使用多個插件，建議先關閉相同功能，再執行 `/cless audit`。報告只比較插件名稱，不能判斷其他插件的個別開關。

| 模組 | 操作與限制 |
|---|---|
| 潛水艇管理及維修 | `/clsub` 查看各部隊最後記錄、航線、配件、耐久、返航預估、練等參考與戰利品。請先到各部隊工房載入資料。另一角色或其他人改派後需回工房更新。 |
| 返航通知與歷史 | 設定可提前 0–120 分鐘提醒。`/clsub overlay` 切換浮窗。歷史只記錄有讀到艇隻及回航時間的結算，最多 5,000 筆物品。可按部隊、物品、艇名或海域篩選，面板顯示首 100 筆。`/clsub csv` 複製所有符合條件的結果至剪貼簿。 |
| 配件試算 | 展開艇名，按「以此艇等級試算配件」。設定五項最低值及要最大化的屬性。按配件等級和容量搜尋，不會自行購買或換裝。練等清單只按基礎 EXP / 探索分鐘排序，未包含航行時間、解鎖狀態及多點最佳路線。 |
| 維修 | 先選待命潛水艇並打開配件維修頁，再按明示消耗的按鈕。逐件處理零耐久部件，每格只送一次。只認同時包含配件、材料與修理字樣的確認。維修與回收再派遣分開啟動。請勿與 AutoRetainer 同時操作。 |
| 物品商店資訊 | 背包物品右鍵「CL • NPC 商店及位置」，或 `/clvendor 名稱或編號`。採用當前遊戲語言。第一次選取後於開窗時逐批建索引。點座標開地圖。任務限定、特殊對話、多層地圖及部分商店可能缺漏。 |
| 市場及滑步 | 使用原有 `/clmarket` 及「Slide Guide • 滑步提示」。不註冊 /pmb 或 /slideguide。 |
| 玩家搜尋、FF Logs 及招募隊員 | 玩家右鍵「CL • FF Logs」，或 `/cllogs Name@Hades`、`/cllogs <t>`、`/cllogs <mo>`、`/cllogs <me>`、`/cllogs <1>` 至 `<8>`、`/cllogs party`。小隊最多 8 名。選指標及 FF Logs Zone ID，0 交給 API 選預設分區。點查詢才傳出資料。 |
| 招募詳情 | 同一玩家搜尋開關控制，不需加入隊伍。顯示已知隊長、職業及本機已知隊員。未有姓名時顯示未知，缺原世界須自行填寫。同名可能不同人，不會自動拒絕玩家。 |
| 跳過動畫 | 普通功能另有「實驗性 • 強制略過動畫」開關。預設關閉。開啟後會暫時修改客戶端跳過判斷，可能略過首次劇情或令任務停滯。版本不符保留普通模式。請勿與 SkipCutscene 或 DR 同開。異常請關閉選項並重開遊戲。 |
| 共用黑名單 | 先由成員在電腦上同步同一個私人雲端資料夾。各自在黑名單設定填入本機完整路徑並勾選讀取，約每分鐘合併一次。發布按鈕只分享選定分組的明文姓名，每個安裝一個檔案，重新發布取代自己上一份。停用同步不會刪除已分享的檔案。刪除設定頁顯示的檔名即可撤回。不同成員請勿互相複製含 Writer 的設定。 |
| 工坊休息日 | 切到未來四個工坊均為空白的工作日，確認將同一週最後一個可移動休息日移到當日。保持每週兩日，不覆蓋當前或已排程日。等候回讀，失敗不重送。 |
| 投影染色 | 開啟全空白模板，按「染色及儲存」預覽材料，15 秒內再按一次確認。僅使用普通背包的染劑，可能消耗稀有染劑。按物品資料的順序選擇可用版本，不會自動購買或脫色。嘗試觸發唯一可識別的儲存按鈕，保留遊戲最終確認。失敗時請取消變更並核對材料。 |

### FF Logs 設定

遊戲內百分位使用本人的 FF Logs API 用戶端。於 [FF Logs](https://www.fflogs.com/api/clients/) 管理用戶端，在 Windows 使用者環境變數設定 `CL_FFLOGS_ID` 及 `CL_FFLOGS_SECRET`，完全關閉再重開啟動器及遊戲。不需要將密鑰傳給其他人或寫入插件設定。環境變數可被同一使用者的程式讀取。未設定時仍可開網頁搜尋。查詢向 FF Logs 傳送選定角色姓名、原世界、地區及查詢選項，不傳送本地黑名單或角色內容 ID。未以真實帳號實測。

## 市場及投影注意事項

- **僱員市場**　進入僱員出售清單。輸入物品名才列出普通背包可上架物品，輸入每件價格，再加入整疊預覽。批量比價須先輸入正數底價，只比較本服同品質報價。底價適用整批，逐筆檢查新價格再確認。已提交的交易不會因停止隊列而取消。
- **市場購買**　僅「遊戲本服查價及購買」可建立購買清單。勾選後逐筆核對數量、品質、單價和稅額，輸入總預算。查詢 60 秒內有效，最多 10 筆。已購買部分無法撤銷。遇到延遲、數量不符、價格改變或遊戲不接受請求時，先檢查背包及金幣，切勿立即重送。
- **投影**　取出投影台重複品會移動實際裝備，請先檢查背包。套用收藏時請打開空白模板，確認裝備與染色後由遊戲儲存。若中途拒絕其中一格，請取消未儲存的變更。
- **已知限制**　未在實機測試遊戲按鈕、記憶體位置、交易回應、中文補丁及多插件衝突。不要以自動測試成功作為可安全交易或卸載原插件的依據。

## 測試及回復

這個 DLL 不需安裝 DR 即可建置。105 項 DR、27 項 Simple Tweaks、1 項 Slide Guide 共 133 條對照，合併為 129 個實作名稱。仍有未覆蓋的操作，請勿刪除舊設定。未測試日文客戶端、中文補丁、雙開或實際伺服器操作。

1. 保留原安裝包和設定，將此版解壓到另一目錄。先暫停相同功能，再載入單一 CL Essentials。不要同時載入兩個 CL Essentials 版本。
2. 執行 `/cless audit`。這會將功能狀態複製到剪貼簿，並提示可能重疊的 DR、Simple Tweaks、Slide Guide、Item Vendor Location、FF Logs Viewer、PF Radar、Submarine Tracker、AutoRetainer、SkipCutscene 等。未載入項目可能受版本、停用清單或初始化錯誤影響。關閉表示未開啟，並非載入失敗。這個報告不檢查遊戲結果。
3. 先在非戰鬥環境測試座標、染劑、稱號、招募篩選及查價。確認換區與重登後設定仍在，再逐項驗證自動化。勿同時啟用其他插件的相同佇列。請勿用貴重物品測試。分解不可逆，金幣、抽獎、出航及工坊操作可能消耗資源，停止按鈕只取消後續操作。未核對遊戲版本前保持關閉。
4. 遇到異常先停止隊列。於 `/xlplugins` 停用 CL Essentials，再恢復原插件。切勿在操作進行中更換 DLL。

**外部資料**　市場的「查價 / 更新」或選擇每分鐘監察時會向 Universalis 發送所選物品 ID 及世界編號或資料中心名稱，並顯示最近上傳時間。價格僅供參考。地圖導航另需 vnavmesh，停止路線會影響其當前路徑。

**自動測試範圍**　86 項檢查涵蓋僱員可用狀態與名單姓名核對、共享資料夾讀寫、艇隻配件容量、CSV 轉義、FF Logs 範例資料、換區取消、休息日、染劑數量、交易預算、上架價格、特殊場景編號組合、陸行鳥姿態、材料不足、滑步標記、模組選取、排程演算法、概率、文字、減傷、範例市場回應、匯入格式、金額及部分操作邊界。沒有連接遊戲、實際市場服務或執行遊戲按鈕。

## Simple Tweaks

| 功能 | 編入類別 |
|---|---|
| 大字冷卻 | LargeCooldownCounter |
| 畫作預覽 | PaintingPreview |
| 市場價格 | MarketEnhancements |
| 目標詠唱倒數 | TargetCastbarCountdown |
| 目標HP | TargetHP |
| 自動開推薦視窗 | AutoOpenCommendWindow |
| 青魔技能提示 | BlueActionInfo |
| 可打斷提示 | ImprovedInterruptableCastbars |
| 試穿實際物品 | TryOnCorrectItem |
| 連擊倒數 | ComboTimer |
| 經驗百分比 | ExpPercentage |
| 食藥屬性 | FoodStats |
| 裝備位置 | GearPositions |
| 舊樂譜追蹤 | TrackFadedRolls |
| 任務標記上限 | RemoveQuestMarkerLimit |
| 聊天回覆 | ReplyChannelSwitch |
| 自動開戰利品 | AutoOpenLootWindow |
| 排除他人挖寶怪 | TreasureHuntTargets |
| 精確耐久 | PrecisionDurability |
| 預覽縮放 | CharaViewIncreasedZoom |
| 魔晶石屬性 | MateriaStats |
| 數字分隔符 | AddNumberSeparators |
| 市場搜尋焦點 | AutoFocusMarketboardSearch |
| 材料列表刷新 | AutoRefreshMaterialList |
| 經驗獲得百分比 | ExpGainLevelPercent |
| 快速搜尋 | FastSearch |
| HP盾量 | ShowShieldOnHPBar |

## Daily Routines 截圖對照

左邊編號依四張圖逐行排列。「改寫」及「自寫」標示對應實作的來源。請以備註所列範圍為準，所有項目仍待遊戲驗證。

| # | 功能 | 狀態 | 對應名稱 | 備註 |
|---|---|---|---|---|
| 1 | 工坊生產計畫 | 改寫 | CraftPlan | 材料試排，1–4 工坊，寫入前覆核庫存。可確認移動同週未來休息日。 |
| 2 | 公會儲物櫃 | 改寫 | ChestTransfer | 搜尋、整疊轉移至空格、已載入頁的 NPC 基礎賣價估算。未預載所有頁。 |
| 3 | 天書奇談 | 改寫 | Bingo | 連線機率、開啟未完成的指定副本及組合副本，其他種類可手動搜尋。 |
| 4 | 市場佈告板 | 改寫 | MarketLookup | /clmarket 物品名稱或 ID。支援手動或每分鐘 Universalis 提示。遊戲本服查價另有 10 筆含稅預算購買隊列，跨服快照不可直接購買。遠端請求仍受遊戲狀態及伺服器限制。 |
| 5 | 任務搜尋器 | 改寫 | DutySearch | 副本名稱快取、搜尋、切換套裝及原有設定按鈕。 |
| 6 | 好友名單 | 改寫 | FriendNotes | 搜尋、備註及上線通知 |
| 7 | 收藏品交易 | 改寫 | CollectTurnIn | 限量批次交付，先以一件測試 |
| 8 | 風脈泉 | 改寫 | Currents | 本區風脈及任務地圖定位。可選用 vnavmesh 步行至附近，無跨區傳送。 |
| 9 | 討伐筆記 | 改寫 | HuntNotes | 職業討伐筆記數量、地名及地圖，按怪物名 ID 標記目前已載入的最近目標。尚未覆蓋未載入區域的完整分佈範圍。 |
| 10 | 基本情報時間 | 已編入 | ClockSeconds | 伺服器時間按本機時區顯示至秒，時間無效時改用本機時間。 |
| 11 | 報酬 | 改寫 | FreeGear | 依職業篩選及領取裝備 |
| 12 | 道具分解 | 改寫 | SalvageSearch | 篩選、複製、勾選並確認最多 20 個普通背包 NQ 單件。排除套裝、染色、投影、鑲嵌、不可交易或特殊物品。未自動確認其他提示。 |
| 13 | 稱號 | 自寫 | TitleBook | 搜尋、收藏、選用、取消，從目前篩選結果隨機抽取已解鎖稱號。 |
| 14 | 製作筆記 | 改寫 | RecipeSwitch | 搜尋、轉職和開啟配方 |
| 15 | 輔助職業列表 | 改寫 | PhantomJobs | 篩選及切換輔助職業 |
| 16 | 選擇World組 | 自寫 | CharacterWorlds | 僅列出已載入的角色世界，按資料中心分組。保留原生世界列表。 |
| 17 | 職業切換 | 已編入 | CharacterClassSwitcher | 角色職業頁面切裝 |
| 18 | 溶洞助手 | 已編入 | SastashaHelper |  |
| 19 | 選取招募文字 | 改寫 | SelectableRecruitmentText | 招募留言複製 |
| 20 | 布雷福洛克斯 | 改寫 | BrayfloxsLongstopHelper | 附近鑰匙對話 |
| 21 | 小隊列表標記 | 改寫 | PartyMarkers | 疊加隊友標記 |
| 22 | 商店實際圖示 | 改寫 | ShopIcons | 另列實物圖示 |
| 23 | 終末焦土 | 改寫 | BurnDragon | 核對區域與霧龍台詞後清除目標，霧中嘗試阻止直接指向該怪物的技能。未處理範圍技。 |
| 24 | 老主顧 | 改寫 | Deliveries | 老主顧製作配方捷徑 |
| 25 | 自訂地圖標記 | 改寫 | MyMapPins | 分組、搜尋、改組、刪除、地圖定位、CLP1 批量匯入匯出及去重。 |
| 26 | 簡易採集 | 已編入 | RememberQuickGathering |  |
| 27 | 召喚寵物 | 已編入 | DutyPet | 開始及重開副本後嘗試召喚 |
| 28 | 陸行鳥 | 已編入 | CompanionGreens | 1–15 分鐘補野菜，可選按 HP 和解鎖狀態切換治療、自由及攻擊姿態。 |
| 29 | 宇宙好運道 | 自寫 | CosmicLottery | 已取得抽獎資格後，於轉盤選左右偏好及 1–20 次。只匹配指定續抽詢問，最後一次不自動續抽。未含前往 NPC 及首次購票。 |
| 30 | 任務道具 | 改寫 | QuestItems | 只處理可唯一對應的目標 |
| 31 | 取出非套裝裝備 | 改寫 | ArmoryCleanup | 取出前重查套裝 |
| 32 | 技能目標 | 改寫 | RedirectAction | 指定隊友技能，滑鼠、焦點或自己 |
| 33 | 市場重搜 | 已編入 | RefreshMarketPrices |  |
| 34 | 自動修理 | 已編入 | AutoRepair | 耐久門檻自修。可選副本脫戰自修及手動打開 NPC 修理頁後選擇全部修理，保留付款確認。 |
| 35 | 非常簡單 | 改寫 | EasySolo | 劇情戰難度選擇 |
| 36 | 推薦隊員 | 已編入 | AutoPlayerCommend | 完整角色名優先次序，可關閉隨機候補。投票視窗需開啟。 |
| 37 | 導師進度 | 改寫 | MentorCount | 在辨識到導師隨機時請求成就進度，同時維持角色本機計數。伺服器未回應時只顯示本機記錄。 |
| 38 | 文字清晰 | 改寫 | SharpLabels | 部分文字元件 |
| 39 | 地圖連結 | 改寫 | AutoOpenMapLinks | 自動開啟地圖連結，支援指定頻道及發送者，戰鬥中停用。 |
| 40 | 戰利品 | 已編入 | AutoOpenLootWindow | 與 Simple Tweaks 共用 |
| 41 | 巨集限制 | 自寫 | ChainMacros | /clmacro 1 2 S3 排隊，移除 CL 額外 500 ms，換區或 /clmacro stop 取消後續。保留遊戲巨集鎖、明示等待及伺服器限制。 |
| 42 | 家具放置 | 改寫 | HousingPlacement | 實驗性家具擺放及編輯期間的本機碰撞過濾，會改動記憶體，未驗證新客戶端，建議保持關閉。 |
| 43 | 全套試穿 | 改寫 | Outfit | 檢視角色時試穿 |
| 44 | 跳過動畫 | 改寫 | SceneSkip | 普通模式及可選強制跳過。只處理有可用跳過回呼的動畫，未保證全部劇情。 |
| 45 | 染劑預覽 | 改寫 | DyeSearch | 滑鼠指向染劑物品時顯示色板、搜尋及比較色值，未套用到角色試色。 |
| 46 | 畫作預覽 | 已編入 | PaintingPreview | 與 Simple Tweaks 共用 |
| 47 | 投影台 | 改寫 | Dresser | 搜尋、試穿、掃描同物品同染色重複裝備。勾選最多 20 件並確認取出，每組保留至少一件。未自動整理可存於收藏櫃的裝備。 |
| 48 | 僱員 | 改寫 | Ventures | 按角色選擇開鈴自動收派、跳過失效及未核實的僱員、提取與均分金幣、普通背包整疊上架、手動指定價格或批量比價後產生降價建議。登記城鎮需先到 NPC，逐次手動確認。 |
| 49 | 潛水艇 | 改寫 | Submarines | /clsub 追蹤、配件試算、維修、回收再派遣及戰利品匯出，詳見上文。 |
| 50 | 自動出發 | 已編入 | CommenceDuty | 只按對應職業可選的出發按鈕 |
| 51 | 交任務 | 已編入 | FinishQuest | 需選獎勵時保留手動處理 |
| 52 | 確認肖像 | 已編入 | PortraitConfirm | 只確認 BannerPreview |
| 53 | 副本物體確認 | 改寫 | AutoInDutySelectYes | 限指定副本文字 |
| 54 | 召喚物位置 | 改寫 | PetPlace | 開始及重開時使用分區位置 |
| 55 | 目標標記 | 改寫 | BigMarks | 額外標記顯示 |
| 56 | 衝刺高亮 | 改寫 | SprintGlow | 副本內快捷欄提示 |
| 57 | 地圖標記高亮 | 改寫 | FlagBeam | 地圖旗標光柱 |
| 58 | 狀態技能高亮 | 改寫 | StatusGlow | 主規則及最多 64 組額外狀態、技能及剩餘秒數配對。 |
| 59 | 招募記憶 | 改寫 | RecruitmentDraft | 保存最近一次招募文字、副本、分類及語言，同角色可選擇空白時還原。未還原密碼、隊員身分或職業格。 |
| 60 | 淡化未解鎖技能 | 自寫 | FadeLocked | 依等級及任務解鎖條件淡化技能。 |
| 61 | 隱藏黑名單發言 | 自寫 | ChatShield | 與第 100 項共用名單，快取發言過濾規則。未過濾全部聊天泡泡及遊戲禁言清單。 |
| 62 | 滿級隱藏經驗條 | 已編入 | HideExperienceBar |  |
| 63 | 樂譜 | 已編入 | TrackFadedRolls | 與 Simple Tweaks 共用 |
| 64 | 稀有品 | 改寫 | ExpertDelivery | 排除已裝備或鑲嵌裝備，逐項確認 |
| 65 | FATE道具 | 已編入 | AutoDisplayFateItemCount | 情報列顯示 |
| 66 | 任務對象 | 改寫 | QuestTargets | 附近任務目標 |
| 67 | 玩家人數 | 已編入 | NearbyCount | 情報列開啟附近玩家搜尋、距離排序、點擊選取及以你為目標的人數。只統計已載入玩家。 |
| 68 | 商店資訊 | 改寫 | VendorSearch | /clvendor 名稱或 ID，背包右鍵、金幣與交換商店、NPC 及地圖標記。 |
| 69 | 特殊場景編號 | 改寫 | InstanceNumber | 特殊探索區嘗試讀取場景代碼，連續兩次讀值相同才顯示和通知。記憶體位置不符時留空，其他區域只顯示普通分區號碼。 |
| 70 | 區域切換 | 改寫 | Exits | 附近出口標籤 |
| 71 | 減傷 | 改寫 | PartyMitigation | 按已收錄狀態估算，未涵蓋所有效果 |
| 72 | 準備剩餘時間 | 已編入 | TimerOnDutyWaiting | 出發準備倒數 |
| 73 | 聖靈武器 | 已編入 | AutoDisplayRelicGrowthProgress | 開啟 Relic2Glass 時於情報列顯示 |
| 74 | 隱藏詠唱 | 改寫 | AutoDisplayHiddenCast | 監視目標及戰鬥中 60 距離內 NPC，上限八個。只顯示客戶端可讀的施法，無強制開啟原生隱藏詠唱條。 |
| 75 | 藏寶圖 | 改寫 | AutoDisplayTreasureMapLocation | 讀取藏寶圖位置並開地圖 |
| 76 | 青魔搜尋 | 改寫 | BlueSearch | 文字搜尋及複製 |
| 77 | 木人仇恨 | 改寫 | ResetDummy | /clreset 重置木人 |
| 78 | 旅店 | 自寫 | InnShortcut | /clinn 與附近接待員互動，選定 NPC 後 /clinn set 記住本區接待員，/clinn clear 清除。無跨區傳送。 |
| 79 | 僱員存取 | 改寫 | RetainerTransfer | 整疊轉移至空格 |
| 80 | 退隊加入招募 | 改寫 | JoinListing | 確認退隊後比對單隊招募 ID 及隊長，再嘗試按加入，保留遊戲最終確認。 |
| 81 | 音效 | 改寫 | ChatSoundsEverywhere | 共用音效功能，/clse 1 4 本機播放，最多 16 次 |
| 82 | 那布里亞勒斯 | 已編入 | ChrysalisHelper | 根據單一易傷標示相反球種 |
| 83 | 大廳錯誤 | 改寫 | LobbyReturn | 僅處理已知錯誤代碼 |
| 84 | 招募篩選 | 改寫 | RecruitmentFilter | 包含／排除文字、裝等、空位、副本 ID、新手條件，另列最近一批招募，按空位或裝等排序。 |
| 85 | 染色預覽放大 | 改寫 | DyeSize | 放大染色預覽 |
| 86 | 物品搜尋 | 改寫 | ExpandItemMenuSearch | 物品選單外部搜尋 |
| 87 | 玩家搜尋 | 改寫 | ExpandPlayerMenuSearch | 玩家右鍵、/cllogs 個人及小隊查詢、招募隊員與黑名單提示。 |
| 88 | 不獲島 | 改寫 | NeverreapHelper | 附近石頭互動及影子提示 |
| 89 | 青魔技能組 | 改寫 | BlueLoad | 青魔技能組讀取 |
| 90 | 套裝拖動 | 自寫 | GearDrag | 拖動後確認排序 |
| 91 | 拉姆 | 已編入 | StrikingTreeHelper |  |
| 92 | 新月島 | 改寫 | PhantomBuff | /clpbuff 嘗試一項可用增益 |
| 93 | 檢視銘牌 | 改寫 | AdventurerPlateThroughInspect | 從檢視介面開啟 |
| 94 | 接任務 | 已編入 | AcceptQuest |  |
| 95 | 啟動二 | 改寫 | CuffOfTheFatherHelper | 炸彈提示及清除目標 |
| 96 | 天幕魔導城 | 已編入 | PraetoriumHelper |  |
| 97 | 統一投影 | 改寫 | GlamLibrary | CLG1 匯入、分享、試穿、填入空格及選擇性染色與儲存，保留最終確認。 |
| 98 | 單行貼上 | 改寫 | PasteLines | 單行輸入框合併換行 |
| 99 | 須佐之男 | 已編入 | PoolOfTributeHelper |  |
| 100 | 黑名單 | 自寫 | ChatShield | 共用第 61 項，支援本機分組及透過已同步的私人資料夾合併名單。 |
| 101 | 原生互動 | 改寫 | NearbyInteract | /cluse 指定目標，/cluse near 最近 NPC 或物件，/cluse stop 取消。可於非戰鬥時放寬視角、遮擋及部分跳躍檢查，保留距離和施法限制。 |
| 102 | 領物確認 | 改寫 | ClaimMismatch | 限指定裝備職業或等級提示 |
| 103 | 真實座標 | 已編入 | Coordinates | 情報列顯示 XYZ，點擊複製及標記地圖。 |
| 104 | 複製道具名 | 已編入 | CopyItemName | 限背包選單 |
| 105 | 玩家目標資訊 | 改寫 | PlayerTargetInfoExpand | 情報列顯示玩家目標資訊 |

## 建置

使用 .NET 10、Dalamud API 15 及 Python 3。請在暫存目錄複製上游，prepare.py 會替換該目錄的插件專案並刪除無關功能。

```powershell
git clone https://github.com/Caraxi/SimpleTweaksPlugin.git build-cl
git -C build-cl checkout --detach d6a27f1acf7eb0da4a89459fe23960a9ded769fb
python CLEssentials/prepare.py build-cl
dotnet build build-cl/CLEssentials.csproj -c Release -o out
dotnet run --project CLEssentials/tests/Smoke.csproj -c Release
```

詳見 [來源及作者](SOURCES.md) 和 [授權](LICENSE)。

