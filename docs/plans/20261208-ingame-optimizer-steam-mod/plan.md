# Plan：遊戲內單機最佳化（Steam 模組）

## Context

**問題。** 目前的流程要繞一圈：先在遊戲裡存檔，到網站匯入 `.es3` 存檔並求解，再匯出字串，最後回遊戲用另一個 Module Optimizer Import 模組套用。這個計畫要把「讀模組 → 求解 → 看結果」整個搬進遊戲，不再需要存檔和匯入匯出。

**已確認的決定**（與使用者討論後定案，見 `schema.md` 的情境清單）：

- **新寫一個模組**，獨立成一個 repo：`~/ps-assembler`（本 repo），用遊戲官方的模組載入器，透過 Steam 工作坊發布。不沿用 Module Optimizer Import（拿不到它的原始碼）。
- **網站 repo** 是另一個獨立的 repo。計畫裡的 `grid-optimizer/...` 路徑都在網站 repo；第 2、3、6 步要改那邊的程式，其餘路徑都在本 repo。
- **第一版只做單台機器。** 滑鼠停在機器上按 O，開這台機器的視窗。
- **結果只顯示，不自動搬模組。** Layout 上標出 #編號並附擺放清單，玩家照著擺。
- **「我的 Bag」由模組自己依存檔記錄。** 玩家在遊戲裡用 Alt+左鍵 點真實模組，就加入或移出 Bag。別台機器裡的模組也可以加入，卡片上會標出它在哪台機器。
- **候選模組** = 這台機器裡的模組 + Bag 裡的模組。
- **設定**：每個屬性可選 Auto、Target、Off，可填目標 %，三個屬性可排優先順序。設定依機器種類記錄，不分存檔。
- **外觀**照 `diagrams/layout-design.png`（v4）。配色和控制項取自使用者提供的參考圖 `assets/image.png`。

**平台限制。** 以下依據官方模組文件：github.com/dragonpan2/probably-stolen-modding 的 `ModdingGuide.md`，2026-12-08 讀取。

- **背景執行：** 2026-12-10 的遊戲更新起，載入器會拒絕 `threads`、`reflection-external`、`native`、`dynamic-code` 四種權限。背景工作只能用 `ModHelper.RunInBackground` 和 `RunOnMainThread`；模組被停用時，遊戲會一併取消這些工作。
- **視窗：** 自己的視窗用 `CustomUIManager` 做。改遊戲原本的畫面（例如在機器視窗加按鈕）官方不支援。
- **儲存：** 依存檔的資料用 `ModHelper.SetModData`；不分存檔的檔案用 `WriteModDataFileText`，不需要申請 `files` 權限。
- **按鍵：** 官方按鍵設定不能綁左鍵，所以 Alt+左鍵 要模組自己偵測。
- **函式庫：** 遊戲內建的 `Newtonsoft.Json` 可以直接呼叫，但模組不能自己附一份。

**還不確定的事。** 這幾點由第 0 步實測回答，之後的步驟都以第 0 步的結論為準：

1. 遊戲本體用 Mono 還是 IL2CPP 編譯。
2. 執行中的 `GameItem` 實際有哪些欄位，名稱是什麼。
3. 同時跑好幾個 `RunInBackground` 時，是否真的在多個核心上平行執行。
4. 讀 CPU 核心數會不會被掃描器擋。
5. Alt+左鍵 會不會同時觸發遊戲本身「拿起物品」的動作。
6. 官方視窗元件能不能畫出 7×5 盤面上跨多格的彩色模組。

**授權（上架前必須處理）。** 本 repo 沒有 LICENSE 檔，而 `calculateBoardStats` 等計分邏輯源自原作者的程式。開發可以照常進行；但在第 20 步發布到工作坊之前，必須確認原作者 repo 的授權允許這樣重新散布，或取得他的同意。

**範圍外**（之後再做）：

- 多台機器聯合求解。`engine.ts` 本來就支援多個盤面共用一份模組池（跨盤面借用、同形狀互換），到時主要是補介面，這次只移植單盤面的部分。
- 自動套用版面。
- 網站上依工作類型設定的目標與門檻（job／breakpoint，例如種子、晶片、熟成天數、水的等級）。
- 這次對網站的改動只有第 2 步：把模組解析抽成獨立函式，網站行為不變。

![flowchart](diagrams/flowchart.png)
![class diagram](diagrams/class-diagram.png)
![layout design](diagrams/layout-design.png)

**專案結構**（類別圖裡的兩個套件）：

```
ps-assembler/（本 repo）
├── ModuleOptimizer.sln
├── Directory.Build.props            # 讀環境變數 PS_MANAGED_DIR，指到遊戲的 Managed 資料夾
├── ModuleOptimizer.Core/            # netstandard2.1，不參照遊戲、不開執行緒
├── ModuleOptimizer.Core.Tests/      # net8.0 + xUnit，在 Linux 上跑
├── ModuleOptimizer.Mod/             # netstandard2.1，參照遊戲 DLL（Private=false）
│   └── manifest.xml
├── golden/                          # 網站產生的對照測資（提交進 git）
├── tools/diagrams/                  # 產生設計圖和線框圖的腳本
├── scratch/                         # 暫存（不提交）
└── docs/
    ├── game-api.md                  # 第 0 步的結論
    └── plans/                       # 本計畫
```

---

## Step 0 — 實測遊戲 API 與平台邊界（spike，不屬於 TDD）

File(s)：`scratch/spike-mod/`（拋棄式程式，不提交）、`docs/game-api.md`（提交）
Module/interface：無產品程式，產出的是 `game-api.md` 裡的結論。

寫一個最小的模組放進遊戲的 `Mods/`，逐項確認下表。每一項的實際 API 名稱、限制和數據都寫進 `game-api.md`。

| # | 要確認的事 | 怎麼確認 | 決定什麼 |
|---|---|---|---|
| a | Mono 還是 IL2CPP；Managed 資料夾的路徑 | 看遊戲目錄裡有沒有 `Probably Stolen_Data/Managed/Assembly-CSharp.dll` | `Directory.Build.props` 怎麼設定 |
| b | 遊戲內建 `Newtonsoft.Json` 的版本 | 讀 `Managed/Newtonsoft.Json.dll` 的版本號 | Core 參照哪個版本 |
| c | `GameItem` 的欄位：uniqueId、identifier、名稱、形狀寬度與資料、讀標籤的 API、上層容器 | 用 F9 加一個 debug 按鈕，把滑鼠停留的物品印到 ModLog | `GameInventoryReader` 怎麼寫 |
| d | 機器內模組的格位與方向、機器的擴充階段 | 對一台已經放了模組的機器，用 `MachineHelper.GetModuleInv` 讀出來，再和網站匯入同一個存檔的結果比對 | 怎麼產生 `MachineSnapshot` |
| e | `RunInBackground` 能否平行 | 同時開 1、2、4、8 個純計算工作，各自計時 | `ParallelSearch` 預設開幾個 worker |
| f | 讀 CPU 核心數（`Environment.ProcessorCount` 或 `SystemInfo.processorCount`）是否通過掃描 | F8 執行 `mod-scan` | worker 數能不能依核心數決定 |
| g | Alt+左鍵 會不會讓遊戲拿起物品 | 實際操作 | 用 Alt+左鍵，或改用其他組合 |
| h | `CustomUIManager` 能否畫出 7×5 彩色盤面、跨格模組和 #標籤 | 照設計圖做一個雛形 | `OptimizerWindow` 用官方元件，還是退回 `UnityEngine.UI` |
| i | 最小模組的 `mod-scan` 結果 | F8 執行 `mod-scan` | 確認不需要申請任何權限 |

**是否繼續：** c 或 d 讀不到資料就停下來，回報使用者。e 不能平行時，`ParallelSearch` 仍照計畫寫，worker 數設為 1。h 做不到時，改用 `UnityEngine.UI`。

## Step 1 — 建立 .NET 專案骨架（不加功能）

File(s)：`ModuleOptimizer.sln`、`Directory.Build.props`、`ModuleOptimizer.Core/ModuleOptimizer.Core.csproj`、`ModuleOptimizer.Core.Tests/ModuleOptimizer.Core.Tests.csproj`、`ModuleOptimizer.Mod/ModuleOptimizer.Mod.csproj`、`.gitignore`
Module/interface：無。

- 前置條件：開發機要安裝 .NET 8 SDK（這台目前沒有）。
- Core 專案：`netstandard2.1`、`LangVersion 9`、`Nullable enable`。參照 Newtonsoft.Json，版本依第 0b 步；設成 `ExcludeAssets=runtime`，輸出時不帶 DLL。
- Core.Tests 專案：`net8.0`，用 xUnit，參照 Core 和 Newtonsoft.Json（測試要實際載入）。
- Mod 專案：參照 `$(GameManagedDir)` 底下的 `Assembly-CSharp.dll`、`UnityEngine*.dll`，全部設 `Private=false`。沒有設定 `PS_MANAGED_DIR` 時，`Directory.Build.props` 把 Mod 專案排除在建置之外，Core 和測試在 Linux 上照樣能建置。
- 這一步只建結構，沒有功能。驗證方式：`dotnet build` 成功，`dotnet test` 跑 0 個測試、結果綠燈。

## Step 2 — 網站：把模組解析抽成純函式（重構，網站行為不變）

File(s)：網站 repo 的 `grid-optimizer/src/saveModuleDecode.ts`（新增）、`grid-optimizer/src/components/SaveFileImporter.tsx`、`grid-optimizer/tests/saveModuleDecode.test.mjs`（新增）、`grid-optimizer/tests/helpers/loadTs.mjs`（新增）
Module/interface：`decodeSaveModule(item: SaveItem, ctx: { stuck: boolean }): DecodedModule | null`。內容是 `SaveFileImporter.tsx` 第 268–440 行：判斷是不是模組、顏色、形狀、效果與效果值、是否卡住、基礎數值、uid。路徑和 id 仍由元件負責。

- **Red：** 在 `tests/saveModuleDecode.test.mjs` 寫測試。`.ts` 檔用 `tests/helpers/loadTs.mjs` 載入，做法和 `scripts/abtest.mjs` 一樣用 vite 的 `ssrLoadModule`，因為這些 import 沒有寫副檔名。測試內容：
  - 用手寫的存檔物品，逐一斷言解出的結果：Performance 4 格、Overclock 5 格、Node (Medium)、帶 Learning Algorithm 的 Quality、卡在機器裡的 Glitched 模組、機器專屬模組、Blender 的化學模組（應回傳 null）、Ruined 模組（應回傳 null）。
  - 這時 `saveModuleDecode.ts` 還不存在，所以測試失敗。
- **Green：** 把那段程式原樣搬進 `saveModuleDecode.ts`，`SaveFileImporter.tsx` 改成呼叫它。
- **Refactor：** `tagValue`、`getIntValObj` 這類只給模組解析用的 helper 跟著搬過去；元件裡還要用的留在原處。這一步不能有重複的程式。
- **驗證網站行為不變：** 在 `scratch/` 放一份真實存檔，重構前後各匯入一次，把 `parsedInventory` 去掉隨機 id 後輸出成 JSON，兩份必須完全相同。`npm test`、`npm run lint`、`npm run build` 都要通過。
- **實作時的調整（2026-12-08）：**
  - 開發機上沒有真實存檔，所以先改用隨機比對：從 git 取出改動前的解析程式，包成函式，和 `decodeSaveModule` 跑同一批 50,000 個隨機存檔物品，結果 0 差異。之後拿到真實存檔（第 118 天的存檔：182 個模組、24 台機器、34 個 Learning Algorithm、沒有卡住的模組），把重構前後的整段匯入流程各包成函式跑同一個存檔，`parsedInventory` 和機器結果完全相同。
  - `npm run lint` 在改動前就有 146 個錯誤（多半是既有程式的 `any`），所以標準改成「不新增錯誤」：改動後 138 個，新檔案 0 個。
  - 既有的 `tests/saveImport.test.mjs` 直接 import `.ts`，要 Node 22.6 以上；開發機和 CI 都是 Node 20，所以改用 `loadTs.mjs` 載入。
  - 元件裡的 `tagValue` 還被工作類型判斷（`savedJobOf`）使用，所以留在元件。搬過去的是 `getShapeFromData`、`parseEffectStr`，以及合併成 `findTagValue` 的 `getTagStrObj`／`getIntValObj`。

## Step 3 — 網站：產生對照測資（工具步驟，沒有產品功能）

File(s)：網站 repo 的 `grid-optimizer/scripts/export-golden.mjs`（新增）；本 repo 的 `golden/orientations.json`、`golden/decode.json`、`golden/board-stats.json`
Module/interface：`node scripts/export-golden.mjs --out ~/ps-assembler/golden`。用 vite 的 `ssrLoadModule` 載入網站的模組（同 `abtest.mjs` 的做法）。輸出位置一律由 `--out` 指定，網站 repo 不必知道本 repo 在哪裡。

產出三份檔案：

- `orientations.json`：每種形狀的 `PRECOMPUTED_ORIENTATIONS`。
- `decode.json`：Step 2 的測試物品，加上用固定 seed 隨機產生的模組物品，每筆都附上 `decodeSaveModule` 的輸出。
- `board-stats.json`：用固定 seed 產生 300 個隨機合法盤面，涵蓋三種擴充階段、Evaporator、各種效果和相鄰關係，每個盤面附上 `calculateBoardStats` 的總和與每個模組的數值。

所有檔案的 JSON key 依字母排序。這一步是測試工具，驗證方式是連跑兩次，輸出必須逐位元組相同。

## Step 4 — ModuleShapes

File(s)：`ModuleOptimizer.Core/Shapes/ModuleShapes.cs`、`ModuleOptimizer.Core.Tests/Shapes/ModuleShapesTests.cs`
Module/interface：`ModuleShapes.Orientations(ModuleShape) → IReadOnlyList<Orientation>`，`Orientation` 裡有 `Cells: (int dx, int dy)[]`。

- **Red：** `OrientationsMatchGolden`：讀 `golden/orientations.json`，逐一比對每種形狀的方向數量和每個方向的格子。
- **Green：** 移植 `constants.ts` 的 `SHAPE_DEFINITIONS` 和 `utils.ts` 產生方向的邏輯，先旋轉再翻面，並照網站的方式去除重複的方向。
- **Refactor：** 方向在靜態建構時算好一次；命名照網站的形狀名稱，例如 `L4_Base`、`P5`。

## Step 5 — ItemSnapshot 與 ModuleDecoder

File(s)：`ModuleOptimizer.Core/Snapshots/ItemSnapshot.cs`、`ModuleOptimizer.Core/Modules/Module.cs`、`ModuleOptimizer.Core/Modules/ModuleDecoder.cs`、`ModuleOptimizer.Core.Tests/Modules/ModuleDecoderTests.cs`
Module/interface：`ModuleDecoder.Decode(ItemSnapshot, bool stuck) → Module?`、`ModuleDecoder.IsModule(ItemSnapshot) → bool`。

- **Red：**
  - `DecodeMatchesGolden`：對 `golden/decode.json` 的每一筆，解出的顏色、形狀、效果、效果值、基礎數值、是否卡住、uid 都要和網站一致；網站回傳 null 的物品，C# 也要回傳 null。
  - `IsModuleRejectsChemModules`：補上一個明確的反例。
- **Green：** 照 `saveModuleDecode.ts` 移植。物品名稱對照用 `saveImport.ts` 的 `ITEM_NAMES`，內容放進 Step 6 產生的 `machine-rules.json`，不手抄。
- **Refactor：** 顏色判斷、形狀判斷、效果解析各寫成一個私有方法，`Decode` 只負責依序呼叫。

## Step 6 — MachineRules（含資料產生腳本）

File(s)：網站 repo 的 `grid-optimizer/scripts/export-machine-rules.mjs`（新增，以 `--out` 指定輸出位置）；本 repo 的 `ModuleOptimizer.Core/Data/machine-rules.json`（產生，嵌入為資源）、`ModuleOptimizer.Core/Rules/MachineRules.cs`、`ModuleOptimizer.Core.Tests/Rules/MachineRulesTests.cs`
Module/interface：`MachineRules.Load()`、`Defaults(machineType) → ObjectiveSettings`、`Fits(Module, machineType) → bool`、`IsSpecial(Module) → bool`、`LockedCells(machineType, tier) → int[]`、`NameOf(identifier) → string`。

- **Red：**
  - Furnace 的預設值等於網站的 `defaultIgnoreStats`、`defaultTargetStats`、`defaultMaximizeStats` 換算後的結果（測試的期望值也來自同一份 JSON，以確保 C# 讀檔和換算都正確）。
  - 機器專屬模組只能放進對應的機器，例如 Nutrifruit 只能放 Hydroponic；Alarm Transmitter 可以放進 Desequencer。
  - 擴充 0 次封鎖四角加中央十字共 9 格、擴充 1 次封鎖四角、擴充 2 次不封鎖，Evaporator 是 4×4。
- **Green：** 寫腳本，從網站的 `machineDefaults.ts`、`constants.ts`（`MACHINE_MODULES`、`fitsMachine`）、`useOptimizer.ts`（`initializeBoard`、`isSpecialModule`）、`saveImport.ts`（`ITEM_NAMES`）匯出資料；C# 端只讀這份 JSON。
- **Refactor：** 判斷規則只放在 `MachineRules`。`ModuleDecoder` 要用 `ITEM_NAMES` 時也改從這裡取。

## Step 7 — BoardStatsCalculator

File(s)：`ModuleOptimizer.Core/Stats/BoardStatsCalculator.cs`、`ModuleOptimizer.Core/Stats/Board.cs`、`ModuleOptimizer.Core.Tests/Stats/BoardStatsCalculatorTests.cs`
Module/interface：`BoardStatsCalculator.Calculate(Board, IReadOnlyList<Candidate>) → BoardStats`，回傳總和與每個模組的數值。`Board` 是 35 格的 `short[]`，-1 表示空格、-2 表示封鎖，和 `typedCore.ts` 同一套表示法。

- **Red：** `MatchesGoldenBoards`：`golden/board-stats.json` 的 300 個盤面，總和與每個模組的數值都要逐項相等。
- **Green：** 逐行移植 `useOptimizer.ts` 的 `calculateBoardStats` 和 `utils.ts` 的 `computeItemStats`、`roundStat`，包括 `STAT_EPSILON` 的處理。
- **Refactor：** 每種位置效果（Node、Receiver、Side Mount、Top Mount、Negative Feedback）各寫成一個方法。跑一次 profile，確認計算過程不會配置新的記憶體，因為搜尋時這裡會被呼叫非常多次。

## Step 8 — ObjectiveSettings 與 Objective

File(s)：`ModuleOptimizer.Core/Objective/ObjectiveSettings.cs`、`ModuleOptimizer.Core/Objective/Objective.cs`、`ModuleOptimizer.Core.Tests/Objective/ObjectiveTests.cs`
Module/interface：`ObjectiveSettings { Priority, Modes, Targets }` 加上 `ToJson`/`FromJson`；`Objective.Score(BoardStats, placedCount, bonuses) → TierScore`；`TierScore : IComparable<TierScore>`。

- **Red：**
  - 目標比最大化優先：一個達到目標但最大化的屬性較低的版面，要贏過沒達到目標但最大化屬性較高的版面。
  - 多個屬性之間依優先順序比。
  - 設成 Off 的屬性不影響分數。
  - 其他都相同時，模組少的版面勝；Overclock 和 Learning 模組的加分照 `engine.ts` 的 `OVERCLOCK_BONUS`、`LEARNING_BONUS`。
  - JSON 存進去再讀出來，內容不變。
- **Green：** 照 `engine.ts` 的分層計分方式移植，只處理一個盤面。
- **Refactor：** 加分常數集中放在 `Objective`，並附上和網站對應的註解。

## Step 9 — SearchSession（單盤面搜尋）

File(s)：`ModuleOptimizer.Core/Search/SearchSession.cs`、`ModuleOptimizer.Core/Search/SearchTuning.cs`、`ModuleOptimizer.Core.Tests/Search/SearchSessionTests.cs`、`ModuleOptimizer.Core.Tests/Search/SearchBenchmarkTests.cs`
Module/interface：`new SearchSession(Board start, IReadOnlyList<Candidate> pool, Objective, MachineRules, string machineType, int seed, SearchTuning)`、`Step(int iterations)`、`Best`、`BestScore`。

- **Red：**
  - 同一個 seed 跑同樣的步數，結果完全相同。
  - 任何時候的版面都合法：不重疊、不放進封鎖格、同一個模組不放兩次、只放 `Fits` 為 true 的模組。
  - 小規模情境裡已知最佳解的找得到：例如剛好能填滿的一組模組，在 N 次迭代內要拼出全滿的版面；目標 20% 時要找出最省模組的解。
  - 中途停下來再接著跑，結果和一口氣跑完相同。
- **Green：** 移植 `engine.ts` 的單盤面路徑：拆掉部分再補回（從幾個候選裡挑最好的放，`DRAW_TOURNAMENT`）、同形狀互換、停滯就大幅拆掉、從最佳紀錄重新開始。`SearchTuning` 對應網站的 `EngineTuning`，預設值相同。
- **Refactor：** 拆掉、補回、互換各寫成獨立方法；亂數只用建構時給的 `System.Random(seed)`。
- **效能基準（不是一般單元測試，標成 `[Trait("Category","Bench")]`）：** 用 `export-golden.mjs` 讓網站引擎在 3 種情境各跑 10 秒，記下最佳分數。C# 在相同時間內要達到網站分數的 98% 以上。

## Step 10 — BestRecord 與 StallClock

File(s)：`ModuleOptimizer.Core/Search/BestRecord.cs`、`ModuleOptimizer.Core/Search/StallClock.cs`、`ModuleOptimizer.Core.Tests/Search/BestRecordTests.cs`、`ModuleOptimizer.Core.Tests/Search/StallClockTests.cs`
Module/interface：`BestRecord.Offer(Board, TierScore) → bool`、`Snapshot()`；`StallClock(StallWindow window)` 有 `Observe(TierScore, long nowMs)`、`Progress(long nowMs) → double`、`Due(long nowMs) → bool`。

- **Red：**
  - `BestRecord`：多個執行緒同時送出，最後留下的是分數最高的；較差的會被拒絕。
  - `StallClock`：用假時鐘測試。停滯門檻是從開始算起經過時間的一半，最短 2 秒、最長 5 秒；只有明顯的進步才重新計時（照 `significant` 和 `TARGET_PROGRESS_SHARE`、`MAX_PROGRESS_SHARE`），只有次要條件變好不算；`Progress` 介於 0 和 1 之間。
- **Green：** 移植 `stall.ts` 的 `createStallClock` 和 `significant`；`BestRecord` 用一把 `lock`。
- **Refactor：** 2 秒、5 秒這組範圍做成 `StallWindow` 參數，預設值和網站相同；第 19 步依實測再調整。

## Step 11 — IBackgroundRunner 與 ParallelSearch

File(s)：`ModuleOptimizer.Core/Search/IBackgroundRunner.cs`、`ModuleOptimizer.Core/Search/ParallelSearch.cs`、`ModuleOptimizer.Core.Tests/Search/ParallelSearchTests.cs`、`ModuleOptimizer.Core.Tests/Support/TaskBackgroundRunner.cs`
Module/interface：

- `IBackgroundRunner.Run(Action<CancellationToken> work, Action onFinished)`、`OnMainThread(Action)`。
- `ParallelSearch.Start(SearchRequest, int workers, IBackgroundRunner, Action<SearchProgress> onProgress)`、`Stop()`。
- `SearchProgress { Best, BestScore, Evaluated, StallProgress, Finished }`。

- **Red：**
  - 用 `TaskBackgroundRunner`（只放在測試專案，因為裡面用了 `Task.Run`）跑 4 個 worker，最後結果等於各 worker 最佳結果中的最高分。
  - 呼叫 `Stop()` 後，所有 worker 在 200 ms 內停下。
  - 停滯到期時自動結束，`Finished` 為 true。
  - 進度回呼都經由 `OnMainThread` 送出。
  - 另用一個同步執行的 runner 跑 1 個 worker，結果是固定的。
- **Green：** 每個 worker 的迴圈：`Step(batch)` → `Offer` → 檢查取消。主執行緒定時讀 `BestRecord` 並交給 `StallClock`。每個 worker 用不同的 seed，tuning 輪流套用 `parallel.ts` 的 `PRESETS`。
- **Refactor：** 確認 Core 裡沒有任何 `System.Threading.Tasks`、`Thread` 或 `ThreadPool` 的呼叫，搜尋原始碼並在測試裡斷言。

## Step 12 — Bag 與 BagToggleRule

File(s)：`ModuleOptimizer.Core/Bag/Bag.cs`、`ModuleOptimizer.Core/Bag/BagEntry.cs`、`ModuleOptimizer.Core/Bag/BagToggleRule.cs`、`ModuleOptimizer.Core.Tests/Bag/BagTests.cs`
Module/interface：`Bag.Toggle(ItemSnapshot) → BagAction`，`BagAction` 有三種結果：`Added(number)`、`Removed(number)`、`Rejected(reason)`。另有 `Bag.Remove(number)`、`Bag.ToJson()`、`Bag.FromJson(string)`。

- **Red：**
  - 加入時編號遞增；移出後編號不再使用，再加入同一件物品會拿到新編號。
  - 對同一個 uid 第二次 Toggle 是移出。
  - 不是模組的物品被拒絕並附原因，Bag 不變。
  - 位置路徑會保存下來。
  - JSON 存進去再讀出來，內容不變，包括下一個要用的編號。
- **Green：** 照 schema 實作；判斷是不是模組用 `ModuleDecoder.IsModule`。
- **Refactor：** 移除時只依 uid 或編號，不依名稱。

## Step 13 — CandidatePool

File(s)：`ModuleOptimizer.Core/Snapshots/MachineSnapshot.cs`、`ModuleOptimizer.Core/Search/CandidatePool.cs`、`ModuleOptimizer.Core.Tests/Search/CandidatePoolTests.cs`
Module/interface：`CandidatePool.Build(MachineSnapshot, Bag, MachineRules, Func<int, ItemSnapshot?> currentItemByUid) → IReadOnlyList<Candidate>`，`Candidate { Module, Label, LocationPath, StartCell? }`。

- **Red：**
  - 機器內的模組也在 Bag 裡時，只出現一次，標籤用它在 Bag 的 #編號。
  - 放不進這台機器的模組和特殊模組會被排除；卡在這台機器裡的模組保留，而且固定在原位。
  - 機器內不在 Bag 裡的模組，標籤是 `M1`、`M2`…（依格位由上到下、由左到右編號）。
  - `currentItemByUid` 找得到物品時，用最新的快照和位置；找不到時沿用 Bag 裡存的快照，並標記為「位置未知」。
- **Green：** 照上述規則實作。
- **Refactor：** 標籤的產生寫成一個獨立的私有方法。

## Step 14 — ResultPresenter

File(s)：`ModuleOptimizer.Core/Presentation/ResultPresenter.cs`、`ModuleOptimizer.Core.Tests/Presentation/ResultPresenterTests.cs`
Module/interface：`ResultPresenter.Comparison(BoardStats current, BoardStats best, ObjectiveSettings) → ComparisonRow[]`、`Placements(Board best, IReadOnlyList<Candidate>) → PlacementRow[]`、`TargetsReached(...) → string[]`。

- **Red：**
  - 比較表三列，數值格式和網站相同（`formatStatValue`）。
  - 擺放清單依每個模組最左上那格排序，座標寫成 (x,y)，附上標籤、名稱和方向。
  - 達成的目標列成文字，例如「純度 ≥ 20%」。
- **Green：** 實作。
- **Refactor：** 數值格式化只寫在這一處。

## Step 15 — 模組進入點與載入（只能在遊戲內驗證）

File(s)：`ModuleOptimizer.Mod/manifest.xml`、`ModuleOptimizer.Mod/ModuleOptimizerMod.cs`、`ModuleOptimizer.Mod/ModBackgroundRunner.cs`
Module/interface：`ModuleOptimizerMod : IMod`；`ModBackgroundRunner : IBackgroundRunner`，內部呼叫 `ModHelper.RunInBackground` 和 `RunOnMainThread`。

- manifest 內容：`<ID>module_optimizer</ID>`（實際名稱上架前再確認），`<GameVersions>` 寫第 0 步確認的版本，`<Assemblies>` 列出 Core 和 Mod 兩個 DLL，`<Capabilities/>` 留空。
- 這一步沒有可在遊戲外測試的邏輯。手動驗證：F8 執行 `mod-scan module_optimizer`，declared 和 detected 都是空的，沒有 `DEPRECATED` 行；啟用並重開遊戲後，ModLog 有載入紀錄。

## Step 16 — GameInventoryReader

File(s)：`ModuleOptimizer.Mod/Game/GameInventoryReader.cs`、`ModuleOptimizer.Mod/Debug/SnapshotDump.cs`
Module/interface：`ReadItem(GameItem) → ItemSnapshot`、`ReadMachine(GameItem) → MachineSnapshot?`，機器內模組用 `MachineHelper.GetModuleInv`。

- **Red（跨遊戲與網站的對照）：** 在 F9 加一個 debug 按鈕「Dump snapshots」，把所有機器和背包模組的快照寫進模組資料夾的 `snapshots.json`。再寫一個測試 `ModuleOptimizer.Core.Tests/Modules/DumpCrossCheckTests.cs`：如果 `scratch/` 裡有 dump 檔和同一時間存下的存檔，就把 dump 用 `ModuleDecoder` 解出來，和網站 `decodeSaveModule` 解同一個存檔的結果逐件比對（依 uid）。沒有這兩個檔案時，這個測試標成 Skip。
- **Green：** 依 `game-api.md` 實作讀取。
- **Refactor：** 遊戲的 API 名稱只出現在這個檔案。

## Step 17 — 加入／移出 Bag（HoverTracker、InputWatcher、Toast、BagRepository）

File(s)：`ModuleOptimizer.Mod/Input/HoverTracker.cs`、`ModuleOptimizer.Mod/Input/InputWatcher.cs`、`ModuleOptimizer.Mod/UI/Toast.cs`、`ModuleOptimizer.Mod/Storage/BagRepository.cs`
Module/interface：`HoverTracker.Hovered`；`InputWatcher` 是模組自己的 MonoBehaviour；`BagRepository.Load()`、`Save(Bag)`，Bag 以 JSON 存在 `SetModData("module_optimizer", "bag", ...)`。

所有判斷邏輯已經在 Step 12 測過。這一步只做串接，用手動清單驗證情境 1–3：

1. 對背包裡的模組按 Alt+左鍵，出現「已加入 Bag #1」。
2. 再按一次，出現「已移出 Bag」。
3. 對別台機器裡的模組按 Alt+左鍵，加入成功，Bag 卡片顯示「在 Furnace 1」。
4. 對不是模組的物品按 Alt+左鍵，出現「只能加入模組」。
5. 睡覺存檔後重開遊戲，Bag 和 #編號都還在。
6. 換一個存檔，看到的是另一份 Bag。
7. 玩家正在設定按鍵時（`SuppressHotkeys`），Alt+左鍵 和 O 都沒有反應。

## Step 18 — 視窗與設定（OptimizerWindow、SettingsRepository）

File(s)：`ModuleOptimizer.Mod/UI/OptimizerWindow.cs`、`ModuleOptimizer.Mod/UI/LayoutGridView.cs`、`ModuleOptimizer.Mod/Storage/SettingsRepository.cs`
Module/interface：`OptimizerWindow.Open(MachineSnapshot)`、`Render(SearchProgress)`；`SettingsRepository.Load(machineType)`、`Save(machineType, ObjectiveSettings)`，設定存在 `WriteModDataFileText("settings.json")`。

- 只能在遊戲內驗證：要顯示的內容都由 Step 14 的 `ResultPresenter` 產生並已測過，這一步只負責把它畫出來，不另寫單元測試，改用下面的手動清單。
- 照 `layout-design.png` 的版面實作：
  - 左欄：Layout 分頁（最佳化後／目前版面）、7×5 盤面、擺放清單、比較表、優先順序。
  - 右欄：Bag 分頁（我的 Bag／機器內模組）、篩選、卡片和 ✕、捲軸。
  - 底部：狀態列、停滯倒數條，以及開始、停止、清空 Bag 三個按鈕。
- 盤面用官方元件還是 `UnityEngine.UI`，依第 0h 步的結論。
- 手動驗證情境 4、5：
  - 開視窗後，機器種類、擴充階段和目前版面都正確。
  - 改設定、關掉遊戲再開，設定還在。
  - 換一個存檔，同種機器的設定仍然相同。
  - 沒改過的機器種類顯示網站的預設值。

## Step 19 — 串接求解（開始、停止、即時更新）

File(s)：`ModuleOptimizer.Mod/UI/OptimizerWindow.cs`、`ModuleOptimizer.Mod/ModuleOptimizerMod.cs`
Module/interface：沿用前面的介面：`CandidatePool.Build` → `ParallelSearch.Start` → 用 `ResultPresenter` 更新畫面。

- 只能在遊戲內驗證：求解、停滯判斷、取消都已在 Step 9–11 用 `TaskBackgroundRunner` 測過，這一步只換成遊戲的 runner 並串上視窗，所以用下面的手動清單驗證。
- 錯誤處理：例外只在以下幾處 catch：按鈕 callback、`onFinished`、快捷鍵處理。完整訊息寫進 ModLog，並顯示在狀態列。
- 手動驗證情境 6、7、9：
  - 求解時遊戲 FPS 不下降，用 F8 的 FPS 顯示或外部工具量測。
  - 停滯倒數條會動；找到更好的解時歸零重新計時。
  - 停滯到期、按停止、關掉視窗，三種情況都會停下來。
  - 用 F8 停用模組時，背景搜尋跟著停止。
  - 在 3 種機器上，結果和網站對同一組模組的結果差距不超過 2%，網站用同一個存檔匯入、只勾這台機器。
  - 若遊戲內搜尋明顯比網站慢，在這一步調整 `StallWindow` 和 worker 數。

## Step 20 — 打包與發布到 Steam 工作坊

File(s)：`build/package.ps1`（Windows）、`build/workshop.vdf.template`、`ModuleOptimizer.Mod/preview.png`、`README.md`；網站 repo 的 `README.md` 加一行連到工作坊頁面
Module/interface：`package.ps1` 建置 Release，把 manifest、兩個 DLL 和 `preview.png` 放進 `dist/ModuleOptimizer/`。

- 這一步是打包與發布，不改變任何功能，所以沒有新的測試。
- 發布前必須先完成 Context 的授權確認。
- 依官方文件「Publishing with steamcmd」上傳：第一次發布不填 `publishedfileid`，之後更新時填上。
- 手動驗證：用另一個 Steam 帳號或另一台電腦訂閱，啟用並重開遊戲，跑一次第 17–19 步的手動清單。

---

## Verification

```bash
# website repo (Step 2, 3, 6)
cd <website repo>/grid-optimizer && npm test && npm run lint && npm run build
node scripts/export-golden.mjs --out ~/ps-assembler/golden
node scripts/export-machine-rules.mjs --out ~/ps-assembler/ModuleOptimizer.Core/Data/machine-rules.json
git -C ~/ps-assembler diff --exit-code golden ModuleOptimizer.Core/Data   # a rerun produces no changes

# Core (Step 4–14; runs on Linux)
cd ~/ps-assembler && dotnet test ModuleOptimizer.Core.Tests --filter "Category!=Bench"
dotnet test ModuleOptimizer.Core.Tests --filter "Category=Bench"   # benchmark, run manually

# Mod (Step 15–20; Windows with the game installed)
set PS_MANAGED_DIR=...\Probably Stolen_Data\Managed
dotnet build ~/ps-assembler -c Release
# In game: F8 → mod-scan module_optimizer, then the manual checklists of Step 17–19
```

The diagrams render with `java -DPLANTUML_LIMIT_SIZE=8192 -jar ~/plantuml.jar -tpng diagrams/*.puml`. The layout design and the wireframe come from `tools/diagrams/gen_design.py` and `gen_wireframe.py` (draw.io): `python3 tools/diagrams/gen_design.py <out>.drawio`, then `xvfb-run -a drawio --export`.

## Critical Files

**Added or changed** (paths under `grid-optimizer/` are in the website repo):

- 本 repo 的全部內容
- `grid-optimizer/src/saveModuleDecode.ts`、`grid-optimizer/src/components/SaveFileImporter.tsx`（Step 2）
- `grid-optimizer/scripts/export-golden.mjs`、`grid-optimizer/scripts/export-machine-rules.mjs`
- `grid-optimizer/tests/saveModuleDecode.test.mjs`、`grid-optimizer/tests/helpers/loadTs.mjs`
- `README.md`

**Read-only references** (sources for the port, all in the website repo):

- `grid-optimizer/src/solver/engine.ts`（搜尋與分層計分；第 1032 行同形狀互換、第 1485 行跨盤面借用，留給之後的多台模式）
- `grid-optimizer/src/solver/stall.ts`、`grid-optimizer/src/solver/parallel.ts`（停滯判斷、`PRESETS`）
- `grid-optimizer/src/hooks/useOptimizer.ts`（`calculateBoardStats` 第 229 行、`initializeBoard` 第 180 行、`isSpecialModule` 第 723 行）
- `grid-optimizer/src/utils.ts`、`grid-optimizer/src/constants.ts`、`grid-optimizer/src/machineDefaults.ts`、`grid-optimizer/src/saveImport.ts`
- 官方模組文件：github.com/dragonpan2/probably-stolen-modding `ModdingGuide.md`（Background work、Custom UI、Machine Windows、Saving Mod Data、Capabilities and the Scanner、Steam Workshop 各節）
