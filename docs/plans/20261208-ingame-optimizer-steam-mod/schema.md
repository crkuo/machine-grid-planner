# Schema Rationale：遊戲內單機最佳化（Steam 模組）

## Scenarios this schema must support

1. **加入 Bag。** 玩家在遊戲背包或任何一台機器裡，滑鼠停在一個真實模組上，按滾輪（或備用鍵 M）。這個模組就以 #編號加進「我的 Bag」，畫面跳出「已加入 Bag #n」的提示。如果它在別台機器裡，Bag 卡片上會標出它在哪一台。
2. **移出 Bag。** 對已經在 Bag 裡的模組再按一次滾輪，或點卡片右上角的 ✕，就移出 Bag。按滾輪時停在不是模組的物品上，只提示「只能加入模組」，Bag 不變。
3. **Bag 跟著存檔。** Bag 依存檔分開記錄。換存檔看到的是另一份 Bag；重開遊戲後，同一個存檔的 Bag 還在，#編號也不變。
4. **開視窗。** 玩家滑鼠停在一台機器上按滾輪（或備用鍵 M），打開這台機器的最佳化視窗。機器種類、擴充階段（哪些格子被封鎖）、機器內目前的模組都自動帶入。視窗先顯示目前版面和目前數值。
5. **基本設定。** 每個屬性可以設成 Auto（最大化）、Target（硬性下限，可填目標 %）或 Off（不計分），三個屬性可以拖曳排序優先順序。設定依機器種類記住，對所有存檔都有效；沒改過的機器種類用網站 `machineDefaults.ts` 的預設值。
6. **求解。** 按「開始最佳化」後，候選模組是「這台機器裡的模組」加上「Bag 裡的模組」，排除放不進這台機器的模組（別台的機器專屬模組、特殊模組，規則同網站的 `fitsMachine` / `isSpecialModule`）。求解在背景跑，遊戲畫面不能卡住。
7. **看結果。** 求解過程中，Layout 分頁、比較表和停滯倒數條會隨時更新。停滯到期、按停止或關掉視窗時，求解結束，保留最好的版面。結果只顯示：Layout 格子上標 #編號，旁邊列出擺放清單（#編號、名稱、座標），玩家照著擺，模組不會自動搬。
8. **數值和網站一致。** 同一個版面，遊戲內算出的性能、品質、效率要和網站 `calculateBoardStats` 的結果完全相同。
9. **遊戲改版或開發者封鎖時能停下來。** 模組被停用時，背景搜尋要跟著停；不能用 12/10 起被拒絕的能力（`threads`、`reflection-external`、`native`、`dynamic-code`）。

## ItemSnapshot / MachineSnapshot / PlacedSnapshot

**Serves scenario(s):** 1、4、6、8、9
**Why this shape:**

- 背景執行緒不能碰 Unity 和遊戲物件（情境 9），所以主執行緒先把需要的資料抄成這三個純資料物件，背景只讀它們。Core 也因此不必參照遊戲，可以在 Linux 上跑測試。
- 欄位對齊存檔 `saveItems` 的欄位，因為存檔就是遊戲物件序列化的結果，網站已經有整套解讀規則：
  - `Identifier`：例如 `system_module_fineness`，用來判斷模組種類，不受語言影響（`saveImport.ts` 的 `ITEM_NAMES`）。
  - `ShapeWidth`、`ShapeData`、`Blocks`：形狀資料。
  - `Tags`：原始標籤，包括 `BONUS_PERCENTAGE_*_INT`、效果字串、`MODULE_STUCK_TAG`。標籤不在這裡先解讀，全部交給 `ModuleDecoder`，規則只寫在一個地方。
- `ItemSnapshot.LocationPath`：模組目前所在的路徑，例如 `Inv. > Machine Bay 1 > Furnace 1`。情境 1 要靠它在卡片上標出「在 Furnace 1」。
- `MachineSnapshot.Tier`：擴充階段，用來決定封鎖格（情境 4）。
- `PlacedSnapshot`：機器內模組的格位和方向，用來顯示目前版面，也是求解的起點（情境 4、7）。

**Rejected alternatives:** 在遊戲裡把整個存檔序列化成 JSON，交給網站那套解析程式。這樣每次都要序列化整個背包，而且解析規則還是得用 C# 重寫一次。

## ModuleShapes

**Serves scenario(s):** 7、8
**Why this shape:** 每種形狀旋轉、翻面後的方向，照搬 `utils.ts` 的 `PRECOMPUTED_ORIENTATIONS`，方向編號必須和網站完全相同。這樣對照測資（golden）可以逐格比對，擺放清單上的方向也和網站代碼一致。

## ModuleDecoder

**Serves scenario(s):** 1、2、6、8
**Why this shape:** 有兩個方法：

- `Decode(ItemSnapshot) → Module`：解出顏色、形狀、效果與效果值、是否卡住、基礎數值。
- `IsModule(ItemSnapshot)`：判斷是不是模組。

規則來源是 `SaveFileImporter.tsx` 第 268–440 行解析模組的那段。網站這段寫在 React 元件的閉包裡，沒辦法單獨呼叫，所以匯出對照資料時，是把這個元件原封不動包成函式來執行；結果凍結在 `golden/decode*.json`，C# 版逐筆比對（情境 8，見下方「凍結的對照資料」）。
`IsModule` 也是 `BagToggleRule` 判斷「是不是模組」的依據（情境 2），所以這個判斷只寫在這一處。

## Module

**Serves scenario(s):** 6、7、8
**Why this shape:**

- `Uid`：遊戲裡每件物品的 `uniqueId`。Bag 用它認同一件物品（情境 2、3），擺放清單用它對應到 #編號。
- `BaseStats` 和 `Effects` 分開存：Node、Receiver、Side Mount、Top Mount、Negative Feedback 這些效果要看相鄰關係或盤面邊緣才能算，只能在 `BoardStatsCalculator` 裡算。
- `IsSpecial`：情境 6 的排除規則在建立候選時用一次，求解器內部不再判斷。

## MachineRules

**Serves scenario(s):** 4、5、6
**Why this shape:** `machine-rules.json` 是從網站程式一次性匯出的，之後在本 repo 手動維護。內容包括：

- 每種機器的預設設定：`defaultIgnoreStats`、`defaultTargetStats`、`defaultMaximizeStats`。
- 機器專屬模組的對應表（`fitsMachine`）。
- 各擴充階段的封鎖格（`initializeBoard`），以及 Evaporator 的 4×4 盤面。

C# 只讀這份檔案，規則不寫死在程式裡。

**Rejected alternatives:** 把 `machineDefaults.ts`（823 行）手動翻成 C#。網站一改，兩邊就要同步維護。

## Bag / BagEntry / BagToggleRule

**Serves scenario(s):** 1、2、3
**Why this shape:**

- `BagEntry` 有四個欄位：`Number`（#編號）、`Uid`、`Snapshot`（加入當下的 ItemSnapshot）、`LocationPath`。
- **為什麼存快照：** 視窗打開時，玩家可能人在別處，Bag 裡的模組不一定讀得到，所以加入時就把當下的資料存下來。開視窗時會用 uid 找回現在的物品，找得到就更新快照和位置（`CandidatePool` 處理）。
- **#編號只增不減，移出後也不重用：** 玩家照著擺的時候，#編號必須一直指同一個模組（情境 3、7）。
- `BagToggleRule.Decide` 只回傳三種結果：加入、移出、拒絕（附原因）。判斷和存檔分開，所有分支都能在遊戲外測試。
- `Bag.ToJson` / `FromJson`：用遊戲內建的 Newtonsoft.Json。官方文件說遊戲內建的這個函式庫可以直接用，但模組不能自己附帶一份。

## CandidatePool / Candidate

**Serves scenario(s):** 1、6、7
**Why this shape:** `Build(machine, bag, rules)` 的處理順序：

1. 合併機器內模組和 Bag 模組；同一個 uid 只算一次（Bag 裡的模組也可能正好在這台機器裡）。
2. 依 `MachineRules.Fits` 和 `IsSpecial` 排除放不進這台的模組。
3. 每個候選帶一個顯示標籤：Bag 模組用它的 #編號；機器內不在 Bag 裡的模組用 `M1`、`M2`…。

標籤由這裡統一決定，Layout 格子、擺放清單和 Bag 卡片才會一致（情境 7）。

## BoardStatsCalculator

**Serves scenario(s):** 7、8
**Why this shape:** 逐行翻譯 `useOptimizer.ts` 的 `calculateBoardStats`（第 229 行）和 `utils.ts` 的 `computeItemStats` / `roundStat`，整數截斷的方式也照抄。正確性用 `golden/board-stats.json` 的 300 個隨機版面和網站算出的數值來比對。

## ObjectiveSettings / Objective

**Serves scenario(s):** 5、6
**Why this shape:**

- `ObjectiveSettings` 有三個欄位：`Priority`（三個屬性的順序）、`Modes`（每個屬性是 Auto、Target 或 Off）、`Targets`（Target 模式的目標 %）。這就是情境 5 的「基本設定」。網站上的 job／breakpoint（種子、晶片、熟成天數、水的等級）不在這一版的範圍內。
- `Objective.Score` 回傳分層分數：
  1. 先比目標達成度，依優先順序。
  2. 再比要最大化的屬性，依優先順序。
  3. 都一樣時比次要條件（模組少者勝，Overclock 和 Learning 模組有小額加分）。

  順序和 `engine.ts` 開頭說明的計分方式一致，只是限定在一個盤面。

## SearchSession

**Serves scenario(s):** 6、7
**Why this shape:**

- `Step(iterations)` 一次只跑一段，然後回到呼叫端。背景工作必須能隨時檢查取消（情境 9），而且主迴圈要在兩段之間把新紀錄交給 `BestRecord`。
- 建構子收 `seed` 和 `tuning`：同一個 seed 結果固定，測試才寫得出確定的斷言；不同的 tuning 讓幾組平行搜尋各走不同路線，網站 `parallel.ts` 的 `PRESETS` 也是這樣做。
- 搜尋方法照搬 `engine.ts` 的單盤面部分：拆掉一部分再補回、從幾個候選裡挑最好的放、同形狀互換、停滯就大幅拆掉重來、從最佳紀錄重新開始。多盤面才需要的部分（跨盤面借用、遷移）不移植，見 plan「之後再做」。

## BestRecord

**Serves scenario(s):** 6、7
**Why this shape:** 好幾組背景搜尋會同時回報結果。`Offer` 用一把鎖比較分數，只收比目前更好的；`Snapshot` 給主執行緒讀取最新的最佳紀錄。分數比較只寫在這一處。

## StallClock

**Serves scenario(s):** 7
**Why this shape:** 移植 `stall.ts` 的 `createStallClock` 和 `significant`。停滯門檻是：從開始算起經過時間的一半，最短 2 秒、最長 5 秒。遊戲內是否要拉長這個範圍，要實測後再調整，所以做成可以設定的參數。

- `Progress(now)`：停滯倒數條的比例。
- `Due(now)`：停滯到期，求解自動結束。

時間由呼叫端傳入，測試時用假時鐘。

## IBackgroundRunner / ParallelSearch

**Serves scenario(s):** 6、9
**Why this shape:**

- **Core 自己不能開執行緒：** Core 的 DLL 會跟著模組上架，一樣會被掃描，用了 `Task.Run` 就被拒絕。所以 Core 只定義介面 `IBackgroundRunner`，實作放在 Mod 端（`ModBackgroundRunner` 呼叫 `ModHelper.RunInBackground`），測試端另外實作一個用 `Task.Run` 的版本，測試專案不會上架。
- `ParallelSearch.Start(..., workers, runner)`：開 N 個 `SearchSession`，各用不同 seed 和 tuning，迴圈裡依序做 `Step`、`Offer` 給 `BestRecord`、檢查取消；主執行緒用 `StallClock` 判斷要不要停。
- N 預設多少要看第 0 步實測：同時跑幾個 `RunInBackground` 是否真的平行，以及讀 CPU 核心數會不會被掃描器擋。

## ResultPresenter / ComparisonRow / PlacementRow

**Serves scenario(s):** 7
**Why this shape:** 把「目前數值、最佳數值、設定、候選標籤」轉成視窗要顯示的資料：

- 比較表的每一列：屬性、目前、最佳化後、模式、目標。
- 擺放清單的每一列：#編號、名稱、座標 (x,y)、方向。

這段是純函式，所以顯示內容可以在遊戲外測試；`OptimizerWindow` 只負責把這些資料畫出來。

## MachineGridPlannerMod

**Serves scenario(s):** 1–7、9
**Why this shape:** 官方載入器要求的 `IMod` 進入點，只負責註冊 hook、建立 `InputWatcher`、讀設定，不放邏輯。
依 CLAUDE.md 的錯誤處理規則，以下這些地方就是模組的「endpoint」：快捷鍵的處理、視窗按鈕的 callback、背景工作結束後的 `onFinished`。例外只在這些地方 catch，完整訊息寫進 ModLog，並顯示在視窗狀態列或提示上。Core 一律把錯誤往外丟，不自己吞掉。

## HoverTracker

**Serves scenario(s):** 1、2、4
**Why this shape:** 按鍵當下呼叫遊戲公開的 `RenderHandler.RaycastElement<GameItem>(Input.mousePosition)`，遊戲自己的快速移動也是這樣找滑鼠下的物品，不用等提示框出現。備用做法是 `ModHook.OnCreateTooltip` 記下最後一件物品。兩種都不必修改遊戲原本的畫面（官方不支援改原本的 UI）。

## InputWatcher

**Serves scenario(s):** 1、2、4
**Why this shape:** 模組自己掛的 MonoBehaviour，在 `Update` 裡偵測按鍵：

- 滾輪按下：讀遊戲的 `KeyBindHelper.GetKeyDown(KeyBindHelper.FLIP_ITEM_ALT)`，拖曳物品時（`ItemMouseDragHandler.current.IsDraggingItem`）略過，因為那時是翻面。玩家把翻面改綁別的鍵，我們也跟著。
- 備用鍵（預設 M）：放進官方的按鍵設定，玩家可以自己改。滾輪已經被翻面佔用，不能再當成模組的按鍵設定。
- 停在模組上是加入或移出 Bag，停在機器上是開視窗；兩者不會同時被滑鼠指到。

**Rejected alternatives:** Alt、Ctrl、Shift+左鍵（遊戲的快速移到倉庫、背包、展示櫃）；O（顯示操作提示）；右鍵和 Ctrl+右鍵（遊戲一定會打開物品選單，要再把它關掉）。

`KeyBindHelper.SuppressHotkeys` 為 true 時（玩家正在設定按鍵）跳過偵測。在自己的元件裡偵測不需要 `threads` 權限。

## GameInventoryReader

**Serves scenario(s):** 1、4、6、8
**Why this shape:** 唯一讀遊戲物品欄位的地方，負責把 `GameItem` 抄成快照。機器內模組透過 `MachineHelper.GetModuleInv(item)` 讀取，所在位置的路徑從上層容器組出來。遊戲改版時只有這裡要改。

## BagRepository / SettingsRepository

**Serves scenario(s):** 3、5
**Why this shape:** 兩者的儲存位置不同，因為兩份資料的範圍不同：

- `BagRepository`：用 `ModHelper.SetModData`。資料跟著存檔走（情境 3），每晚存檔時寫入，Bag 只有幾 KB，符合官方建議的大小。
- `SettingsRepository`：用 `ModHelper.WriteModDataFileText`。不分存檔（情境 5），而且不需要申請 `files` 權限。

## ModBackgroundRunner

**Serves scenario(s):** 6、9
**Why this shape:** `IBackgroundRunner` 在遊戲內的實作，內部呼叫 `ModHelper.RunInBackground` 和 `RunOnMainThread`。模組被停用時，取消信號由遊戲送出，回呼也由遊戲丟棄，所以符合官方規定。

## OptimizerWindow / Toast

**Serves scenario(s):** 1、2、4、5、7
**Why this shape:** 用官方的 `CustomUIManager` 做視窗，排版依 `diagrams/layout-design.png`。7×5 盤面裡跨好幾格的彩色模組能不能直接用官方元件畫出來，要看第 0 步實測；畫不出來，就改用不需要額外權限的 `UnityEngine.UI` 自己畫，這部分包在視窗內部，對外介面不變。
`Toast` 是 overlay 層上的小視窗，用 `ModHelper.Delay` 自動關閉。

## 凍結的對照資料：golden/ 與 machine-rules.json

**Serves scenario(s):** 4、5、6、8
**Why this shape:**

- 兩個 repo 完全切開（使用者的要求）：本 repo 不留任何讀網站的程式。對照資料在 2026-12-08 從網站一次性匯出，提交在本 repo 後凍結。從此 C# 版就是規則的標準。
- 匯出時直接執行網站的程式，沒有另抄一份：數值用網站的 `calculateBoardStats` 算；模組解析則把 `SaveFileImporter.tsx` 原封不動包成函式來跑，因為解析寫在 React 元件裡，沒有可以單獨呼叫的函式。所以凍結下來的，就是網站當時實際跑出的結果。
- 解析的案例，每個物品單獨組成一份存檔交給匯入元件。這樣每筆結果都能對應到唯一一個物品，`stuck` 也由元件自己判斷，C# 解析時拿到的輸入和網站一致。
- `bench.json` 也一起凍結：第 9 步的「達到網站成績的 98%」需要網站的成績，切開之後就跑不了網站引擎了。

**Rejected alternatives:**
- 在網站 repo 把解析抽成純函式：做過，也驗證過行為不變，但會改動網站 repo，使用者不要。
- 在本 repo 保留匯出工具（用 `--site` 指向網站）：網站改規則時可以重新匯出，但兩個 repo 就一直有關聯，使用者選擇完全切開。
- 在本 repo 另抄一份 TypeScript 程式當基準：抄本本身就可能抄錯，對照失去意義。
