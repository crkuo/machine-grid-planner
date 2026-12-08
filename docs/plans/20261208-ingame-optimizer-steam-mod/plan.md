# Plan：遊戲內單機最佳化（Steam 模組）

## Context

**問題。** 目前的流程要繞一圈：先在遊戲裡存檔，到網站匯入 `.es3` 存檔並求解，再匯出字串，最後回遊戲用另一個 Module Optimizer Import 模組套用。這個計畫要把「讀模組 → 求解 → 看結果」整個搬進遊戲，不再需要存檔和匯入匯出。

**已確認的決定**（與使用者討論後定案，見 `schema.md` 的情境清單）：

- **新寫一個模組**，獨立成一個 repo：`~/ps-assembler`（本 repo），用遊戲官方的模組載入器，透過 Steam 工作坊發布。不沿用 Module Optimizer Import（拿不到它的原始碼）。
- **和網站 repo 完全切開**。本 repo 的程式、工具和測試都不依賴網站，也不改動網站。規則是從網站移植來的：計畫裡的 `grid-optimizer/...` 路徑指的是網站原始碼，只在翻譯成 C# 時拿來參考。對照測資、機器規則和效能基準都在 2026-12-08 從網站一次性匯出，提交在本 repo，之後凍結；從此 C# 版就是規則的標準，網站再改規則，遊戲版不會自動跟上。其餘路徑都在本 repo。
- **第一版只做單台機器。** 滑鼠停在機器上按滾輪（沒拿著東西時），開這台機器的視窗。
- **結果只顯示，不自動搬模組。** Layout 上標出 #編號並附擺放清單，玩家照著擺。
- **「我的 Bag」由模組自己依存檔記錄。** 玩家在遊戲裡滑鼠停在真實模組上按滾輪，就加入或移出 Bag。別台機器裡的模組也可以加入，卡片上會標出它在哪台機器。
- **候選模組** = 這台機器裡的模組 + Bag 裡的模組。
- **設定**：每個屬性可選 Auto、Target、Off，可填目標 %，三個屬性可排優先順序。設定依機器種類記錄，不分存檔。
- **外觀**照 `diagrams/layout-design.png`（v4）。配色和控制項取自使用者提供的參考圖 `assets/image.png`。

**平台限制。** 以下依據官方模組文件：github.com/dragonpan2/probably-stolen-modding 的 `ModdingGuide.md`，2026-12-08 讀取。

- **背景執行：** 2026-12-10 的遊戲更新起，載入器會拒絕 `threads`、`reflection-external`、`native`、`dynamic-code` 四種權限。背景工作只能用 `ModHelper.RunInBackground` 和 `RunOnMainThread`；模組被停用時，遊戲會一併取消這些工作。
- **視窗：** 自己的視窗用 `CustomUIManager` 做。改遊戲原本的畫面（例如在機器視窗加按鈕）官方不支援。
- **儲存：** 依存檔的資料用 `ModHelper.SetModData`；不分存檔的檔案用 `WriteModDataFileText`，不需要申請 `files` 權限。
- **按鍵（第 0 步查程式碼後改定，見 `docs/game-api.md`）：** 原本的 Alt+左鍵 和 O 都和遊戲衝突（左 Alt 是「快速移到倉庫」，O 是「顯示操作提示」；Ctrl、Shift+左鍵 也是快速移動，右鍵是物品選單）。改成**滑鼠停在物品上按滾輪**：遊戲的滾輪按鍵只在拖曳物品時翻面，沒拿東西時沒有作用。停在模組上是加入或移出 Bag，停在機器上是開視窗。滾輪已被翻面佔用，不能再放進按鍵設定，所以另外提供一個可改的鍵盤按鍵當備用，預設 **M**（遊戲沒用到）。滑鼠下是哪件物品用遊戲的 `RenderHandler.RaycastElement<GameItem>` 取得。
- **函式庫：** 遊戲內建的 `Newtonsoft.Json` 可以直接呼叫，但模組不能自己附一份。

**還不確定的事。** 這幾點由第 0 步實測回答，之後的步驟都以第 0 步的結論為準：

1. 遊戲本體用 Mono 還是 IL2CPP 編譯。
2. 執行中的 `GameItem` 實際有哪些欄位，名稱是什麼。
3. 同時跑好幾個 `RunInBackground` 時，是否真的在多個核心上平行執行。
4. 讀 CPU 核心數會不會被掃描器擋。
5. 按鍵會不會和遊戲本身的操作衝突（已查：見上方「按鍵」）。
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
├── MachineGridPlanner.sln
├── Directory.Build.props            # 讀環境變數 PS_MANAGED_DIR，指到遊戲的 Managed 資料夾
├── MachineGridPlanner.Core/            # netstandard2.1，不參照遊戲、不開執行緒
├── MachineGridPlanner.Core.Tests/      # net8.0 + xUnit，在 Linux 上跑
├── MachineGridPlanner.Mod/             # netstandard2.1，參照遊戲 DLL（Private=false）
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
| g | 滾輪按下、M 會不會觸發遊戲本身的操作 | 實際操作（程式碼已查：沒拿東西時滾輪沒有作用，M 沒被使用） | 確認用滾輪加 M 備用 |
| h | `CustomUIManager` 能否畫出 7×5 彩色盤面、跨格模組和 #標籤 | 照設計圖做一個雛形 | `OptimizerWindow` 用官方元件，還是退回 `UnityEngine.UI` |
| i | 最小模組的 `mod-scan` 結果 | F8 執行 `mod-scan` | 確認不需要申請任何權限 |

**是否繼續：** c 或 d 讀不到資料就停下來，回報使用者。e 不能平行時，`ParallelSearch` 仍照計畫寫，worker 數設為 1。h 做不到時，改用 `UnityEngine.UI`。

**實測結果（2026-12-08）：** 全部完成，結論和數據在 `docs/game-api.md` 的「第 0 步遊戲內實測」。影響後續步驟的有：
- 第 15–16 步：滑鼠下的機器先看命中的物品，沒有就看命中節點所在視窗的 `parentItems`（滑鼠停在機器視窗的空白格或標題列時）。擴充階段從 `state.dict` 讀值，不能用 `IsTag`（標籤可能停用但值仍有效）。d 改成和存檔比對（網站已切開），7 個模組全部相同。
- 第 11 步：8 個背景工作真的同時跑，worker 數可以依 `Environment.ProcessorCount` 決定，不會被掃描擋。
- 第 17 步：彩色格子用無底圖的 Image 染色，不用面板（面板底圖深色，染色相乘後又暗又髒）；跨格模組畫成一整塊、中文字型留到第 17 步確認。
- Mod 專案要多參照 `UnityEngine.TextRenderingModule`（`TextAnchor` 在裡面），已加。

## Step 1 — 建立 .NET 專案骨架（不加功能）

File(s)：`MachineGridPlanner.sln`、`Directory.Build.props`、`MachineGridPlanner.Core/MachineGridPlanner.Core.csproj`、`MachineGridPlanner.Core.Tests/MachineGridPlanner.Core.Tests.csproj`、`MachineGridPlanner.Mod/MachineGridPlanner.Mod.csproj`、`.gitignore`
Module/interface：無。

- 前置條件：開發機要安裝 .NET 8 SDK（這台目前沒有）。
- Core 專案：`netstandard2.1`、`LangVersion 9`、`Nullable enable`。參照 Newtonsoft.Json，版本依第 0b 步；設成 `ExcludeAssets=runtime`，輸出時不帶 DLL。
- Core.Tests 專案：`net8.0`，用 xUnit，參照 Core 和 Newtonsoft.Json（測試要實際載入）。
- Mod 專案：參照 `$(GameManagedDir)` 底下的 `Assembly-CSharp.dll`、`UnityEngine*.dll`，全部設 `Private=false`。沒有設定 `PS_MANAGED_DIR` 時，`Directory.Build.props` 把 Mod 專案排除在建置之外，Core 和測試在 Linux 上照樣能建置。
- 這一步只建結構，沒有功能。驗證方式：`dotnet build` 成功，`dotnet test` 跑 0 個測試、結果綠燈。

## Step 2 — 從網站一次性匯出對照資料（已完成，網站不改動）

File(s)：本 repo 的 `golden/`、`MachineGridPlanner.Core/Data/machine-rules.json`（產出）；匯出用的工具用完即刪，不在 repo 裡
Module/interface：沒有留下的程式。

這一步是測試工具，不是產品功能。C# 版要對照的是網站實際在跑的程式，所以匯出時直接執行網站的程式：用網站自己裝好的 Vite 載入它的 `.ts`；模組解析寫在 React 元件裡，就把 `SaveFileImporter.tsx` 原封不動包成函式來跑。網站 repo 從頭到尾沒有改動。

**實作經過（2026-12-08）：**
- 原本的計畫是在網站 repo 把模組解析抽成 `saveModuleDecode.ts`。這個做法已經完成並驗證過：50,000 個隨機物品，加一個真實存檔（182 個模組、24 台機器），重構前後的結果都相同。但使用者決定網站 repo 不留任何改動，所以全部撤回。
- 之後一度把匯出工具放在本 repo 的 `tools/golden/`，用 `--site` 指向網站。使用者再決定兩個 repo 完全切開，所以匯出一次之後就刪掉工具，產出的資料直接提交、凍結。

## Step 3 — 凍結的對照資料（已完成）

File(s)：`golden/orientations.json`、`golden/decode.json`、`golden/decode-save.json`、`golden/board-stats.json`、`golden/bench.json`、`MachineGridPlanner.Core/Data/machine-rules.json`

每個檔案的內容：

- `orientations.json`：網站 `PRECOMPUTED_ORIENTATIONS` 裡每種形狀的所有方向。
- `decode.json`：2,011 筆，其中 11 筆手寫、2,000 筆用固定 seed 隨機產生。每個物品單獨組成一份存檔，放在背包裡或一台 Furnace 裡，交給網站的匯入元件解析，記下它做出的模組。`stuck` 是匯入元件判斷的結果，也是 C# 解析時拿到的輸入；只有放在機器裡、又帶卡住標籤的物品才是 true，共 55 筆。手寫的 11 筆涵蓋：Performance 4 格、Overclock 5 格、Node (Medium)、帶 Learning Algorithm 的 Quality、效果寫在其他標籤的 Efficiency、卡在機器裡的 Glitched 模組（卡住和沒卡住各一筆）、機器專屬模組、Blender 的化學模組、Ruined 模組、沒有形狀的物品。
- `decode-save.json`：真實存檔（第 118 天）裡的 182 個模組，以及 36 個看起來像模組、但應該解出 null 的物品（機器本體、Module Extractor、擴充套件、化學模組等）。只保留解析會讀的欄位，玩家自訂名稱（`CUSTOM_NAME_TAG`）拿掉。這份資料裡有繁體和簡體中文的物品名稱，每個值也都帶 `<identifier>k__BackingField`。
- `board-stats.json`：300 個用固定 seed 產生的合法盤面，每種擴充階段（含 Evaporator）各 75 個；214 個有節點相鄰、110 個有負數相鄰，也有卡住的模組、Alarm、Junk、Blast 和機器專屬模組。每個盤面附上網站 `calculateBoardStats` 的總和、每塊模組的數值和所有計數。盤面格子用 `-1` 空、`-2` 封鎖、其餘是 `pieces` 的索引，和 `typedCore.ts` 同一套表示法。
- `bench.json`：第 9 步效能基準的情境和網站的成績。模組池是存檔裡 166 個可以自由搬動的模組。情境只用第一版的基本設定：Furnace Auto、AgeWell 品質目標 250、擴充 1 次的 Moisture Farm Auto。每個情境用網站引擎跑 3 次、每次 10 秒，記下每次的總和。
- `machine-rules.json`：12 種機器的預設設定（忽略哪些屬性、目標、要最大化哪些屬性；Mirage Projector 沒有存檔的商店吸引力資料，所以維持 Auto），以及找到這種機器用的名稱關鍵字。另外有 49 種模組的基礎數值、是不是特殊模組、是不是機器專屬、能放進哪些機器（null 表示每台都能放）；各擴充階段的封鎖格；41 個物品識別碼對應的名稱。

所有檔案的 JSON key 依字母排序。匯出時連跑兩次，輸出逐位元組相同。之後這些資料不再重新產生；C# 版的規則若要修改，要連這裡的資料一起手動改。

## Step 4 — ModuleShapes

File(s)：`MachineGridPlanner.Core/Shapes/ModuleShapes.cs`、`MachineGridPlanner.Core.Tests/Shapes/ModuleShapesTests.cs`
Module/interface：`ModuleShapes.Orientations(ModuleShape) → IReadOnlyList<Orientation>`，`Orientation` 裡有 `Cells: (int dx, int dy)[]`。

- **Red：** `OrientationsMatchGolden`：讀 `golden/orientations.json`，逐一比對每種形狀的方向數量和每個方向的格子。
- **Green：** 移植 `constants.ts` 的 `SHAPE_DEFINITIONS` 和 `utils.ts` 產生方向的邏輯，先旋轉再翻面，並照網站的方式去除重複的方向。
- **Refactor：** 方向在靜態建構時算好一次；命名照網站的形狀名稱，例如 `L4_Base`、`P5`。

## Step 5 — ItemSnapshot 與 ModuleDecoder

File(s)：`MachineGridPlanner.Core/Snapshots/ItemSnapshot.cs`、`MachineGridPlanner.Core/Modules/Module.cs`、`MachineGridPlanner.Core/Modules/ModuleDecoder.cs`、`MachineGridPlanner.Core.Tests/Modules/ModuleDecoderTests.cs`
Module/interface：`ModuleDecoder.Decode(ItemSnapshot, bool stuck) → Module?`、`ModuleDecoder.IsModule(ItemSnapshot) → bool`。

- **Red：**
  - `DecodeMatchesGolden`：對 `golden/decode.json` 的每一筆，解出的顏色、形狀、效果、效果值、基礎數值、是否卡住、uid 都要和網站一致；網站回傳 null 的物品，C# 也要回傳 null。
  - `IsModuleRejectsChemModules`：補上一個明確的反例。
- **Green：** 照網站 `SaveFileImporter.tsx` 解析模組的那段（`getShapeFromData` 和模組迴圈）移植。物品名稱對照用 `saveImport.ts` 的 `ITEM_NAMES`，內容放進 Step 6 產生的 `machine-rules.json`，不手抄。
- **Refactor：** 顏色判斷、形狀判斷、效果解析各寫成一個私有方法，`Decode` 只負責依序呼叫。

**實作結果（2026-12-08）：**
- `ModuleDecoder` 改成實例類別，建構時傳入 `MachineRules`，因為解析要查物品名稱、機器專屬模組和特殊模組。所以第 6 步的 `MachineRules.Load()`、`NameOf`、`IsMachineModuleName`、`IsSpecialName` 在這一步就先建好了。
- 基礎數值（網站 `getBaseStats`）放在 `Modules/BaseStats.cs`，解析時算效果值要用，第 7 步計分也會用。
- 存檔格式的物品由 `Snapshots/SaveItemJson.cs` 讀成 `ItemSnapshot`，測試和第 16 步的對照都用它。
- 和網站不同的一處：整數標籤找到了、但值裡沒有 `valueInt` 時，網站會算出 NaN，C# 當成 0。測資裡沒有這種物品。
- 結果：`decode.json` 2,011 筆、`decode-save.json` 218 筆全部一致。

## Step 6 — MachineRules（含資料產生腳本）

File(s)：`MachineGridPlanner.Core/Data/machine-rules.json`（第 3 步已產出，嵌入為資源）、`MachineGridPlanner.Core/Rules/MachineRules.cs`、`MachineGridPlanner.Core.Tests/Rules/MachineRulesTests.cs`
Module/interface：`MachineRules.Load()`、`Defaults(machineType) → ObjectiveSettings`、`Fits(Module, machineType) → bool`、`IsSpecial(Module) → bool`、`LockedCells(machineType, tier) → int[]`、`NameOf(identifier) → string`。

- **Red：**
  - Furnace 的預設值等於網站的 `defaultIgnoreStats`、`defaultTargetStats`、`defaultMaximizeStats` 換算後的結果（測試的期望值也來自同一份 JSON，以確保 C# 讀檔和換算都正確）。
  - 機器專屬模組只能放進對應的機器，例如 Nutrifruit 只能放 Hydroponic；Alarm Transmitter 可以放進 Desequencer。
  - 擴充 0 次封鎖四角加中央十字共 9 格、擴充 1 次封鎖四角、擴充 2 次不封鎖，Evaporator 是 4×4。
- **Green：** C# 端讀 `machine-rules.json`。機器種類用 `keyword` 比對機器名稱（小寫後看是否包含）；模組能放哪台機器用 `fits`；封鎖格用 `lockedCells`。
- **Refactor：** 判斷規則只放在 `MachineRules`。`ModuleDecoder` 要用 `ITEM_NAMES` 時也改從這裡取。

**實作結果（2026-12-08）：**
- `Defaults` 回傳 `MachineDefaults { Ignore, Targets, Maximize }`，不是 `ObjectiveSettings`：`ObjectiveSettings` 到第 8 步才有，而且它還包含玩家調過的優先順序，由第 8 步從預設值建出來。
- 封鎖格拆成兩步：`Tier(machineName, upgradeStage)` 照網站匯入時的規則算出擴充階段（Evaporator 是 0；其他機器是升級次數 0–2 加 1，沒有或超出範圍時當成 1），`LockedCells(tier)` 再查封鎖格。
- 找不到機器種類時 `Defaults` 丟出例外（附上機器名稱），不默默套用預設值。

## Step 7 — BoardStatsCalculator

File(s)：`MachineGridPlanner.Core/Boards/BoardStatsCalculator.cs`、`MachineGridPlanner.Core/Boards/Board.cs`、`MachineGridPlanner.Core/Boards/BoardStats.cs`、`MachineGridPlanner.Core/Modules/ItemStats.cs`、`MachineGridPlanner.Core.Tests/Boards/BoardStatsCalculatorTests.cs`
Module/interface：`BoardStatsCalculator.Calculate(Board, IReadOnlyList<Candidate>) → BoardStats`，回傳總和與每個模組的數值。`Board` 是 35 格的 `short[]`，-1 表示空格、-2 表示封鎖，和 `typedCore.ts` 同一套表示法。

- **Red：** `MatchesGoldenBoards`：`golden/board-stats.json` 的 300 個盤面，總和與每個模組的數值都要逐項相等。
- **Green：** 逐行移植 `useOptimizer.ts` 的 `calculateBoardStats` 和 `utils.ts` 的 `computeItemStats`、`roundStat`，包括 `STAT_EPSILON` 的處理。
- **Refactor：** 每種位置效果（Node、Receiver、Side Mount、Top Mount、Negative Feedback）各寫成一個方法。跑一次 profile，確認計算過程不會配置新的記憶體，因為搜尋時這裡會被呼叫非常多次。

**實作結果（2026-12-08）：**
- 檔案放在 `MachineGridPlanner.Core/Boards/`（`Board.cs`、`BoardStats.cs`、`BoardStatsCalculator.cs`），命名空間 `Boards`，不是 `Stats/`：數值型別本身就叫 `Stats`，命名空間同名會互相遮蔽。測試在 `MachineGridPlanner.Core.Tests/Boards/`。
- 介面改成 `new BoardStatsCalculator(IReadOnlyList<Module>)` 再 `Calculate(Board, Stats[]? pieceStats)`：建構時先算好每個模組自己的數值（網站的 `precomputed`），盤面格子存的是模組在清單裡的索引。計算器持有工作用的緩衝區，所以每個搜尋執行緒各用一個。`Candidate` 到第 13 步才有，計算器只需要模組本身。
- 模組自己的數值（網站 `computeItemStats` 和 `roundStat`）放在 `Modules/ItemStats.cs`。
- 結果：`board-stats.json` 300 個盤面的總和、每塊數值和各項計數全部一致。故意把 Top Mount 的判斷改錯時，有 40 個盤面不符，表示測試抓得到錯誤。另加 `CalculateAllocatesNothing`：建好計算器後，1,000 次計算配置 0 位元組。

## Step 8 — ObjectiveSettings 與 Objective

File(s)：`MachineGridPlanner.Core/Scoring/ObjectiveSettings.cs`、`MachineGridPlanner.Core/Scoring/Objective.cs`、`MachineGridPlanner.Core/Scoring/TierScore.cs`、`MachineGridPlanner.Core.Tests/Scoring/ObjectiveTests.cs`
Module/interface：`ObjectiveSettings { Priority, Modes, Targets }` 加上 `ToJson`/`FromJson`；`Objective.Score(BoardStats, placedCount, bonuses) → TierScore`；`TierScore : IComparable<TierScore>`。

- **Red：**
  - 目標比最大化優先：一個達到目標但最大化的屬性較低的版面，要贏過沒達到目標但最大化屬性較高的版面。
  - 多個屬性之間依優先順序比。
  - 設成 Off 的屬性不影響分數。
  - 其他都相同時，模組少的版面勝；Overclock 和 Learning 模組的加分照 `engine.ts` 的 `OVERCLOCK_BONUS`、`LEARNING_BONUS`。
  - JSON 存進去再讀出來，內容不變。
- **Green：** 照 `engine.ts` 的分層計分方式移植，只處理一個盤面。
- **Refactor：** 加分常數集中放在 `Objective`，並附上和網站對應的註解。

**實作結果（2026-12-08）：**
- 檔案放在 `MachineGridPlanner.Core/Scoring/`（命名空間 `Scoring`），理由和第 7 步一樣：類別 `Objective` 不能和命名空間同名。
- 介面改成 `new Objective(ObjectiveSettings, IReadOnlyList<Module>, MachineRules)` 再 `Score(Board, BoardStats) → TierScore`：平手時要看盤面上「有哪些模組」（Overclock、還在成長的 Learning Algorithm、只設目標時持有模組的價值），所以要盤面本身，不能只給數量和加分。
- `ObjectiveSettings` 用 `StatMode { Auto, Target, Off }` 表示每個屬性，另有 `FromDefaults(MachineDefaults)`。
- 第一版不含網站的 `cheapEnergyAt`（耗能已低於每天 4 點後，Efficiency 再多就幾乎不加分）。效能基準 `bench.json` 也是在不含它的設定下錄的，兩邊一致。之後要加，屬於設定擴充。

## Step 9 — SearchSession（單盤面搜尋）

File(s)：`MachineGridPlanner.Core/Search/SearchSession.cs`、`MachineGridPlanner.Core/Search/SearchTuning.cs`、`MachineGridPlanner.Core.Tests/Search/SearchSessionTests.cs`、`MachineGridPlanner.Core.Tests/Search/SearchBenchmarkTests.cs`
Module/interface：`new SearchSession(Board start, IReadOnlyList<Candidate> pool, Objective, MachineRules, string machineType, int seed, SearchTuning)`、`Step(int iterations)`、`Best`、`BestScore`。（實作時改為 `new SearchSession(SearchProblem, int seed, SearchTuning)`，見下方實作結果）

- **Red：**
  - 同一個 seed 跑同樣的步數，結果完全相同。
  - 任何時候的版面都合法：不重疊、不放進封鎖格、同一個模組不放兩次、只放 `Fits` 為 true 的模組。
  - 小規模情境裡已知最佳解的找得到：例如剛好能填滿的一組模組，在 N 次迭代內要拼出全滿的版面；目標 20% 時要找出最省模組的解。
  - 中途停下來再接著跑，結果和一口氣跑完相同。
- **Green：** 移植 `engine.ts` 的單盤面路徑：拆掉部分再補回（從幾個候選裡挑最好的放，`DRAW_TOURNAMENT`）、同形狀互換、停滯就大幅拆掉、從最佳紀錄重新開始。`SearchTuning` 對應網站的 `EngineTuning`，預設值相同。
- **Refactor：** 拆掉、補回、互換各寫成獨立方法；亂數只用建構時給的 `System.Random(seed)`。
- **效能基準（不是一般單元測試，標成 `[Trait("Category","Bench")]`）：** 情境和網站的成績在 `golden/bench.json`（3 個情境，網站各跑 3 次、每次 10 秒）。C# 用同一個模組池和設定跑 10 秒：目標要和網站一樣達成；每個要最大化的屬性，要達到網站 3 次成績中位數的 98% 以上。

- **實作結果（2026-12-08）：**
  - **介面和原計畫不同：** 問題本身包成 `SearchProblem(modules, start, settings, rules, machineName)`，由它算出固定模組、卡住模組和可用的模組；`SearchSession(problem, seed, tuning)` 只管搜尋。所有搜尋執行緒共用同一個唯讀的 `SearchProblem`，第 11 步平行時不用各自重算。
  - **多拆出三個檔案：** `ModuleTable`（每個模組在內層迴圈要查的資料，對應 typedCore.ts 的陣列）、`SearchPool`（模組池的支配剪枝，對應 useOptimizer.ts 的 `buildSearchPool`）、`PlacementEvaluator`（一次擺放的評分，對應 `evalPlacement`）。
  - **卡住的模組完全不動：** 網站允許固定模組在盤面內移動，但遊戲不能搬卡住的模組，所以這裡釘在原位。只是鎖定（機器專屬）但沒卡住的模組，仍和網站一樣可以在盤面內移動。
  - **不依賴時鐘：** 網站每 12 ms 檢查一次要不要精修、每次精修 60 ms。這裡改成每 256 次迭代檢查一次、每次最多 1,000,000 次擺放評估，同一個 seed 不論機器快慢結果都一樣。
  - **沒移植的部分：** `cheapEnergyAt`（第一版沒有便宜電力時段的設定，錄網站成績時也沒開）、多盤面的跨盤面借用和互換（多台機器之後再做）。
  - **效能基準改成比 5 次的中位數，並且只在 Release 跑：** 單次結果的落差太大，網站自己在 furnace-auto 也是 3 次裡有 1 次只到 2865。C# 單次 seed 2、3 都停在 2870，低於門檻 2910.6；5 次裡有 3 次達到 2970（和網站最好的一樣），中位數通過。Debug 版每秒的迭代次數只有 Release 的約四分之一，所以 Debug 時跳過這個測試。
  - **基準結果（Release，每次 10 秒，約 150–175 萬次迭代）：** furnace-auto 中位數 2970（網站中位數 2970）；agewell-quality-target-250 五次都達成目標；moisture-farm-auto-tier2 五次都是 11500（網站中位數 11500）。

## Step 10 — BestRecord 與 StallClock

File(s)：`MachineGridPlanner.Core/Search/BestRecord.cs`、`MachineGridPlanner.Core/Search/StallClock.cs`、`MachineGridPlanner.Core.Tests/Search/BestRecordTests.cs`、`MachineGridPlanner.Core.Tests/Search/StallClockTests.cs`
Module/interface：`BestRecord.Offer(Board, TierScore) → bool`、`Snapshot()`；`StallClock(StallWindow window)` 有 `Observe(TierScore, long nowMs)`、`Progress(long nowMs) → double`、`Due(long nowMs) → bool`。

- **Red：**
  - `BestRecord`：多個執行緒同時送出，最後留下的是分數最高的；較差的會被拒絕。
  - `StallClock`：用假時鐘測試。停滯門檻是從開始算起經過時間的一半，最短 2 秒、最長 5 秒；只有明顯的進步才重新計時（照 `significant` 和 `TARGET_PROGRESS_SHARE`、`MAX_PROGRESS_SHARE`），只有次要條件變好不算；`Progress` 介於 0 和 1 之間。
- **Green：** 移植 `stall.ts` 的 `createStallClock` 和 `significant`；`BestRecord` 用一把 `lock`。
- **Refactor：** 2 秒、5 秒這組範圍做成 `StallWindow` 參數，預設值和網站相同；第 19 步依實測再調整。

- **實作結果（2026-12-08）：**
  - `BestRecord.Offer` 多收一個 `BoardStats`：視窗要顯示最佳版面的數值，主執行緒不必再算一次。`Snapshot()` 回傳 `BestRecord.Entry`（版面、數值、分數），還沒有人送出時回傳 null。兩邊都存複本，worker 之後改自己的盤面不影響紀錄。
  - `StallWindow` 獨立成一個檔案，`Default` 是網站的 2 秒、5 秒、一半。
  - `StallClock` 只移植了 `observe` 和 `due`，沒有移植 `reset` 和 `due(share)`：網站在停滯時會放寬目標再繼續，那時才需要重新計時；這裡停滯就結束，用不到。

## Step 11 — IBackgroundRunner 與 ParallelSearch

File(s)：`MachineGridPlanner.Core/Search/IBackgroundRunner.cs`、`MachineGridPlanner.Core/Search/ParallelSearch.cs`、`MachineGridPlanner.Core.Tests/Search/ParallelSearchTests.cs`、`MachineGridPlanner.Core.Tests/Support/TaskBackgroundRunner.cs`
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

- **實作結果（2026-12-08）：**
  - **進度改成主執行緒主動讀取：** 原計畫是由 `ParallelSearch` 透過 `OnMainThread` 推送進度回呼。實作改成 `Start(problem, workers, runner, seed, nowMs)` 加上 `Poll(nowMs) → SearchProgress`，由 Mod 每幀（或每隔一段時間）在主執行緒呼叫。這樣停滯判斷和讀紀錄都在同一個執行緒，不需要另外排程；worker 結束的通知仍經由 runner 的 `onFinished` 回到主執行緒。`SearchRequest` 沒有另外做，直接用第 9 步的 `SearchProblem`。
  - **`Finished` 的意思是所有 worker 都已結束：** 停滯或按停止只是要求結束，等每個 worker 跑完手上那一批（約 1–2 ms）、通知回到主執行緒後才算 `Finished`，之後最佳版面不會再變。另外有 `Stalled` 分辨是停滯自動結束，還是玩家或遊戲停掉的。
  - **結束時的版面經過 `SearchSession.ForReport` 處理**（只有目標的機器換回較弱的模組、空格放進閒置的 Learning Algorithm 超頻模組），和網站最後顯示的版面一致。
  - **沒有移植網站的 migration**（落後的搜尋 5 秒沒進步就從紀錄重來）：單台機器的搜尋在最後一次進步後最多 5 秒就停滯結束，migration 來不及發揮作用。
  - **「同步 runner 結果固定」改成「1 個 worker 的結果等於同 seed 的 `SearchSession` 跑同樣次數」：** 同步 runner 會把無限迴圈跑在呼叫端，測不了。新測試一樣能確認結果可重現，也順便驗證 worker 的接線沒有改變搜尋本身。
  - **依第 0 步查到的遊戲行為修正（2026-12-08）：** 遊戲的 `RunInBackground` 在工作丟出例外或被取消時，不會呼叫 `onFinished`；原本靠 `onFinished` 數結束的 worker，遇到這兩種情況搜尋會永遠停在「搜尋中」。改成：
    - worker 在 `finally` 裡自己記錄已結束，`Finished` 是「已結束的 worker 數 = 實際啟動的 worker 數」，不再需要 `onFinished`。
    - worker 丟出的第一個例外記在 `SearchProgress.Error`，其他 worker 跟著停下；例外照樣往外丟，讓遊戲寫進記錄檔。
    - `IBackgroundRunner.Run` 改成回傳 bool（遊戲在模組沒執行時回傳 false）；一個 worker 都沒啟動時，`Start` 丟 `InvalidOperationException`，由 Mod 端的進入點接住。拿掉沒人用的 `OnMainThread`。
    - 測試用的 `TaskBackgroundRunner` 照遊戲的行為：例外記進 `Logged`、不呼叫 `onFinished`；被取消也不呼叫。新增「worker 失敗」和「沒有 worker 啟動」兩個測試；「進度經由主執行緒送出」的測試拿掉，因為 `Poll` 本來就在主執行緒。
    - Core 的 Newtonsoft.Json 參照從 13.0.3 改成遊戲內建的 13.0.2。
  - **Core 用到的同步工具：** `lock`（`Monitor`）、`Interlocked`、`volatile` 和 `CancellationToken`。它們不建立執行緒，但會不會被 `mod-scan` 擋要在第 0 步一起確認。測試 `CoreStartsNoThreads` 會掃描 Core 的原始碼，出現 `Task.Run`、`new Thread`、`ThreadPool` 等就失敗（已用故意放入的 `Task.Run` 確認會抓到）。

## Step 12 — Bag 與 BagToggleRule

File(s)：`MachineGridPlanner.Core/Bag/Bag.cs`、`MachineGridPlanner.Core/Bag/BagEntry.cs`、`MachineGridPlanner.Core/Bag/BagToggleRule.cs`、`MachineGridPlanner.Core.Tests/Bag/BagTests.cs`
Module/interface：`Bag.Toggle(ItemSnapshot) → BagAction`，`BagAction` 有三種結果：`Added(number)`、`Removed(number)`、`Rejected(reason)`。另有 `Bag.Remove(number)`、`Bag.ToJson()`、`Bag.FromJson(string)`。

- **Red：**
  - 加入時編號遞增；移出後編號不再使用，再加入同一件物品會拿到新編號。
  - 對同一個 uid 第二次 Toggle 是移出。
  - 不是模組的物品被拒絕並附原因，Bag 不變。
  - 位置路徑會保存下來。
  - JSON 存進去再讀出來，內容不變，包括下一個要用的編號。
- **Green：** 照 schema 實作；判斷是不是模組用 `ModuleDecoder.IsModule`。
- **Refactor：** 移除時只依 uid 或編號，不依名稱。

- **實作結果（2026-12-08）：**
  - **資料夾和命名空間叫 `Bags`，不是 `Bag`：** 和 `Stats`、`Objective` 一樣，命名空間和類別同名會編譯錯誤。檔案在 `MachineGridPlanner.Core/Bags/`（`Bag`、`BagEntry`、`BagAction`、`BagToggleRule`），測試在 `MachineGridPlanner.Core.Tests/Bags/BagTests.cs`。
  - **`Toggle` 多收位置路徑：** `Toggle(ItemSnapshot item, string locationPath)`，加入時把位置存進 `BagEntry`。
  - **多一種拒絕原因：** 除了「不是模組」，沒有 uid 的物品也拒絕（`NoUniqueId`），否則之後找不回它，也分不出兩件一樣的模組。
  - **快照用存檔的 JSON 格式存：** 新增 `SaveItemJson.Write`，和 `Parse` 互為反向；測試確認存檔裡 218 件物品寫出再讀回，解析結果都不變。
  - **讀到壞掉的 Bag 資料會丟 `FormatException`**（不是 JSON、版本不對、缺欄位、uid 重複、編號超過下一個編號），由 Mod 端的進入點接住並提示，不會默默清空。
  - `Module` 加了 `ToString()`，給記錄檔和測試訊息用。

## Step 13 — CandidatePool

File(s)：`MachineGridPlanner.Core/Snapshots/MachineSnapshot.cs`、`MachineGridPlanner.Core/Search/CandidatePool.cs`、`MachineGridPlanner.Core.Tests/Search/CandidatePoolTests.cs`
Module/interface：`CandidatePool.Build(MachineSnapshot, Bag, MachineRules, Func<int, ItemSnapshot?> currentItemByUid) → IReadOnlyList<Candidate>`，`Candidate { Module, Label, LocationPath, StartCell? }`。

- **Red：**
  - 機器內的模組也在 Bag 裡時，只出現一次，標籤用它在 Bag 的 #編號。
  - 放不進這台機器的模組和特殊模組會被排除；卡在這台機器裡的模組保留，而且固定在原位。
  - 機器內不在 Bag 裡的模組，標籤是 `M1`、`M2`…（依格位由上到下、由左到右編號）。
  - `currentItemByUid` 找得到物品時，用最新的快照和位置；找不到時沿用 Bag 裡存的快照，並標記為「位置未知」。
- **Green：** 照上述規則實作。
- **Refactor：** 標籤的產生寫成一個獨立的私有方法。

- **實作結果（2026-12-08）：**
  - **介面：** `CandidatePool.Build(MachineSnapshot, Bag, MachineRules, ModuleDecoder, Func<long, CurrentItem?>)` 回傳一個 `CandidatePool`，裡面有 `Candidates`、起始版面 `Start`（格子存候選的索引），以及 `ToProblem(ObjectiveSettings)` 直接產生第 9 步的 `SearchProblem`。uid 是 `long`，所以查詢函式收 `long`。
  - **`CurrentItem` 多一個 `StuckInMachine`：** Bag 裡的模組如果現在卡在別台機器裡，拿不出來，就不列為候選。是否卡住由 Mod 端查詢時一起回報。
  - **卡住的判斷：** 機器內的模組 `MODULE_STUCK_TAG` 開著就算卡住（和網站相同），新增 `ModuleDecoder.HasStuckTag`。
  - **機器格子裡不是模組的物品**，它佔的格子在起始版面上標成封鎖，搜尋不會把模組放上去。
  - **格子資料不合理時丟 `ArgumentException`**：超出 7×5、兩件物品重疊、或放在封鎖格上。
  - **機器內的模組不另外用 `Fits` 過濾**：它們本來就在這台機器裡；只是鎖定或卡住的模組照第 9 步的規則固定。
  - `Candidate` 也記下 uid、Bag 編號，以及「位置是否已知」（`LocationKnown`）。

## Step 14 — ResultPresenter

File(s)：`MachineGridPlanner.Core/Presentation/ResultPresenter.cs`、`MachineGridPlanner.Core.Tests/Presentation/ResultPresenterTests.cs`
Module/interface：`ResultPresenter.Comparison(BoardStats current, BoardStats best, ObjectiveSettings) → ComparisonRow[]`、`Placements(Board best, IReadOnlyList<Candidate>) → PlacementRow[]`、`TargetsReached(...) → string[]`。

- **Red：**
  - 比較表三列，數值格式和網站相同（`formatStatValue`）。
  - 擺放清單依每個模組最左上那格排序，座標寫成 (x,y)，附上標籤、名稱和方向。
  - 達成的目標列成文字，例如「純度 ≥ 20%」。
- **Green：** 實作。
- **Refactor：** 數值格式化只寫在這一處。

- **實作結果（2026-12-08）：**
  - **屬性名稱不在 Core 產生：** 原計畫 `TargetsReached` 回傳「純度 ≥ 20%」這樣的文字。屬性的顯示名稱要跟遊戲語言走，屬於視窗（第 17 步）的事，所以改成 `Targets(BoardStats, ObjectiveSettings) → TargetResult[]`，每筆有屬性編號、目標值、目前值和是否達成；未達成的也列出來，視窗可以標成紅色。
  - 比較表和數值文字用 `FormatStat`，和網站 `formatStatValue` 相同（向零截斷，正數加 +）。C# 的 -0 會印成「-0」，測試裡特別確認 -0.5 印成「0%」。
  - **擺放清單的方向**用網站的方向編號（`ModuleShapes.Orientations` 的索引）。找方向的邏輯抽成 `ModuleShapes.OrientationIndexOf`，第 9 步搜尋裡找固定模組方向的地方也改用它，不再各寫一份；改完後效能基準重跑，3 個情境結果和之前相同。
  - 版面上某個模組的格子對不上它任何一個方向時，`Placements` 丟 `ArgumentException`。
  - 順手修了第 7 步的 `CalculateAllocatesNothing`：.NET 在執行中重新編譯熱點程式時，偶爾會在目前執行緒配置少量記憶體，讓測試偶發失敗（4 次裡 1 次）。改成量 5 輪、至少一輪是 0。

## Step 15 — 模組進入點與載入（只能在遊戲內驗證）

File(s)：`MachineGridPlanner.Mod/manifest.xml`、`MachineGridPlanner.Mod/MachineGridPlannerMod.cs`、`MachineGridPlanner.Mod/ModBackgroundRunner.cs`
Module/interface：`MachineGridPlannerMod : IMod`；`ModBackgroundRunner : IBackgroundRunner`，內部呼叫 `ModHelper.RunInBackground` 和 `RunOnMainThread`。

- manifest 內容：`<ID>machine_grid_planner</ID>`（實際名稱上架前再確認），`<GameVersions>` 寫第 0 步確認的版本，`<Assemblies>` 列出 Core 和 Mod 兩個 DLL，`<Capabilities/>` 留空。
- 這一步沒有可在遊戲外測試的邏輯。手動驗證：F8 執行 `mod-scan machine_grid_planner`，declared 和 detected 都是空的，沒有 `DEPRECATED` 行；啟用並重開遊戲後，ModLog 有載入紀錄。

## Step 16 — GameInventoryReader

File(s)：`MachineGridPlanner.Mod/Game/GameInventoryReader.cs`、`MachineGridPlanner.Mod/Debug/SnapshotDump.cs`
Module/interface：`ReadItem(GameItem) → ItemSnapshot`、`ReadMachine(GameItem) → MachineSnapshot?`，機器內模組用 `MachineHelper.GetModuleInv`。

- **Red（遊戲讀到的和存檔寫的對照）：** 在 F9 加一個 debug 按鈕「Dump snapshots」，把所有機器和背包模組的快照寫進模組資料夾的 `snapshots.json`。再寫一個測試 `MachineGridPlanner.Core.Tests/Modules/DumpCrossCheckTests.cs`：如果 `scratch/` 裡有 dump 檔和同一時間存下的存檔，就把 dump 和存檔裡的物品都用 `ModuleDecoder` 解出來（存檔物品的欄位和快照相同，`decode-save.json` 已證明 `ModuleDecoder` 能直接解存檔物品），依 uid 逐件比對。兩邊一致，代表 `GameInventoryReader` 從遊戲物件讀到的欄位和存檔寫下的一樣。沒有這兩個檔案時，這個測試標成 Skip。
- **Green：** 依 `game-api.md` 實作讀取。
- **Refactor：** 遊戲的 API 名稱只出現在這個檔案。

## Step 17 — 加入／移出 Bag（HoverTracker、InputWatcher、Toast、BagRepository）

File(s)：`MachineGridPlanner.Mod/Input/HoverTracker.cs`、`MachineGridPlanner.Mod/Input/InputWatcher.cs`、`MachineGridPlanner.Mod/UI/Toast.cs`、`MachineGridPlanner.Mod/Storage/BagRepository.cs`
Module/interface：`HoverTracker.Hovered`；`InputWatcher` 是模組自己的 MonoBehaviour；`BagRepository.Load()`、`Save(Bag)`，Bag 以 JSON 存在 `SetModData("machine_grid_planner", "bag", ...)`。

所有判斷邏輯已經在 Step 12 測過。這一步只做串接，用手動清單驗證情境 1–3：

1. 滑鼠停在背包裡的模組上按滾輪，出現「已加入 Bag #1」。
2. 再按一次，出現「已移出 Bag」。
3. 對別台機器裡的模組按滾輪，加入成功，Bag 卡片顯示「在 Furnace 1」。
4. 對不是模組的物品按滾輪，出現「只能加入模組」；拖曳物品時按滾輪照舊是翻面，Bag 不變。
4a. 按 M（備用鍵）和按滾輪效果相同；在遊戲選項的按鍵設定裡把 M 改成別的鍵後，新鍵有效。
5. 睡覺存檔後重開遊戲，Bag 和 #編號都還在。
6. 換一個存檔，看到的是另一份 Bag。
7. 玩家正在設定按鍵時（`SuppressHotkeys`），滾輪和備用鍵都沒有反應。

**實作結果（2026-12-08，第 15–17 步一起做，遊戲內驗證待做）：**
- 檔案和計畫不同的地方：`Input/` 改名 `Controls/`（命名空間 `MachineGridPlanner.Mod.Input` 會蓋掉 Unity 的 `Input`）；`HoverTracker` 放在 `Game/`，不是在按鍵當下以外記住任何東西，而是提供 `ItemUnderMouse()` 和 `WindowOwnerUnderMouse()`（第 0 步第四輪的做法）。
- `MachineGridPlannerMod` 是唯一的 endpoint：按鍵處理、`OnGameLoadedInit`、F9 按鈕在這裡 catch，完整例外寫進 ModLog，訊息顯示在 Toast。
- 備用鍵的值由模組自己存在 `PlayerPrefs`（官方文件：「You own the value」）。
- 存檔的 Bag 讀不出來時，`bag` 保持 null、拒絕加入，避免把存檔裡的 Bag 蓋掉。
- 第 16 步的 `DumpCrossCheckTests` 用 `Support/SaveFileItems` 讀存檔（照網站 `readSaveInventory` 的做法）；用第 13 號存檔自己做成的假 dump 跑過一次，163 個模組全部一致，確認對照程式本身沒問題。
- 第 18 步之前，滑鼠停在機器上按鍵只顯示「機器名稱：機器內 N 個物品」並寫記錄。
- F9 另有「Machine Grid Planner: scan」，把掃描報告寫進記錄。
- 部署：`scratch/win/deploy-mod.sh`（不提交）建置後用 scp 放進遊戲的 `Mods/MachineGridPlanner/`。
- **Bag 編號改成重用最小的空號（使用者實測後決定）：** 原本號碼只增不減，移出再加入的模組會拿到新號碼（#2、#3），使用者覺得不符預期。改成加入時拿最小的空號；還在 Bag 裡的模組號碼不變（盤面和擺放清單靠它對照）。存檔格式改為 2（不再存 `nextNumber`），仍能讀格式 1。
- **Bag 只在遊戲存檔（睡覺）時保存：** 這是 `SetModData` 的行為，使用者認為「可以改進，但可接受」。第 18 步在 Bag 面板加一行說明「Bag 的變更會在下次存檔（睡覺）時保存」。之後若要改成立即寫檔，需要依存檔分開的檔案，並把該存檔沒有的模組標成「這個存檔裡找不到」。

## Step 18 — 視窗與設定（OptimizerWindow、SettingsRepository）

File(s)：`MachineGridPlanner.Mod/UI/OptimizerWindow.cs`、`MachineGridPlanner.Mod/UI/LayoutGridView.cs`、`MachineGridPlanner.Mod/Storage/SettingsRepository.cs`
Module/interface：`OptimizerWindow.Open(MachineSnapshot)`、`Render(SearchProgress)`；`SettingsRepository.Load(machineType)`、`Save(machineType, ObjectiveSettings)`，設定存在 `WriteModDataFileText("settings.json")`。

- 只能在遊戲內驗證：要顯示的內容都由 Step 14 的 `ResultPresenter` 產生並已測過，這一步只負責把它畫出來，不另寫單元測試，改用下面的手動清單。
- 照 `layout-design.png` 的版面實作：
  - 左欄：Layout 分頁（最佳化後／目前版面）、7×5 盤面、擺放清單、比較表、優先順序。
  - 右欄：Bag 分頁（我的 Bag／機器內模組）、篩選、卡片和 ✕、捲軸。
  - 底部：狀態列、停滯倒數條，以及開始、停止、清空 Bag 三個按鈕。
- 盤面用官方元件還是 `UnityEngine.UI`，依第 0h 步的結論。
- **封鎖格對照（第 17 步實測發現）：** 有一台熔爐沒有 `MODULE_UPGRADE_STAGE_INT`，規則會當成基本格子。開視窗時把規則算出的封鎖格和機器實際的 `inventoryShape` 比對，不一致就寫警告到記錄，並以 `inventoryShape` 為準。
- 手動驗證情境 4、5：
  - 開視窗後，機器種類、擴充階段和目前版面都正確。
  - 改設定、關掉遊戲再開，設定還在。
  - 換一個存檔，同種機器的設定仍然相同。
  - 沒改過的機器種類顯示網站的預設值。

- **實作結果（2026-12-08）：**
  - 視窗在玩家每次操作時整個重建（同一個 id 重開，保留拖曳後的位置）；搜尋中只更新盤面、比較值、擺放清單和狀態列，每秒最多 10 次。原因：官方元件沒有提供清掉內容再重登元件的方式，重登會在記錄裡留下大量警告。
  - 盤面格子用無貼圖的 Image 上色，標籤是自己加在格子上的 TextMeshPro 文字，字型取自視窗裡的官方標籤。
  - 封鎖格以遊戲回報的格子為準（`MachineSnapshot.BlockedCells`，Core 有測試），和規則不一致時寫警告到記錄。
  - 屬性名稱用遊戲中文介面的「效能／品質／效率」（存檔裡的模組名稱）。
  - 和設計圖不同：優先順序用下拉選單（1–3），不做拖曳；卡片沒有形狀小圖；「永遠置頂」和「選項…」沒做（備用鍵已在遊戲按鍵設定裡）。清空 Bag 要在 3 秒內按兩次。
  - 第 19 步的開始、停止和即時更新一起做了，兩步一起在遊戲內驗證。
  - **使用者看過第一版後的調整：** 拿掉擺放順序清單（使用者認為多餘；`ResultPresenter.Placements` 暫時沒有地方用）；Bag 和機器內模組從卡片改成一行一個的清單，每行前面有模組形狀小圖（方形、L 形…）；盤面上每個模組畫出外框，同色模組相鄰也分得出來；Bag 說明縮成一行。
  - **鎖定（使用者要求新增）：** 機器裡的模組可以按「鎖定」，搜尋時它一定留在這台機器（位置仍可調整，等同網站的 locked）。Core：`Module.Locked()`、`CandidatePool.ToProblem(settings, lockedUids)`，只對本來就在這台機器的模組生效；測試 `PlayerLocksKeepModulesInTheMachine`、`LockedModulesNeverLeave`。鎖定清單依存檔記錄（`LockRepository`，`SetModData("locks")`，和 Bag 一樣在睡覺存檔時保存）；盤面上鎖定的模組用薄荷綠外框。
  - 開始最佳化沒反應的原因：用同一個 id 重開視窗會先關掉舊視窗並執行它的 `onClose`，而 `onClose` 會停止搜尋。重建時忽略這個 `onClose`。
  - **之後使用者要求的功能（2026-12-08）：**
    - **點盤面鎖定：** 點盤面上的模組就能鎖定／解鎖，和清單的鎖定按鈕相同。遊戲的純圖片預設不接收滑鼠，格子要設 `raycastTarget`。
    - **框選批次加入：** 用遊戲的框選選取多個物品後按滾輪（或備用鍵），全部模組一次加入 Bag；只加不移，非模組略過。遊戲把選取存在 `ItemMultiSelectHandler` 的私有欄位，用字面名稱的反射讀取（遊戲型別，依官方規則不需權限）；欄位不見時丟例外，不會默默失效。拖曳整組物品時滾輪照舊翻面。
    - **縮小／放大：** 同一個視窗切換成只剩盤面的小視窗，可調透明度（20–100%），點擊穿透到下面的機器視窗，方便照著手動擺放；標題列、✕、縮小／放大和透明度列仍可點。按鈕是複製遊戲關閉鈕、換上自己畫的像素圖示（`Textures/Items/title_*.png`，由 `tools/icons/draw_title_icons.py` 產生），放在 ✕ 左邊。
    - **語系：** 所有文字改由 `Localization/en.csv`、`zh.csv` 經 `ModHelper.GetLocalized` 取得，跟著遊戲語系；沒有對應檔案的語系用英文。模組和機器名稱改用遊戲自己的顯示名稱（`GetDisplayName`，`CurrentItem.DisplayName`）。視窗開著時切換語系會重建。遊戲只有一種中文（代碼 `zh`），使用者的遊戲顯示繁體，所以 `zh.csv` 用繁體。
    - **其他：** 清單捲軸改細、兩側留 6 px；清單數值改成模組套用自身效果（過載、退化）後的數值，和遊戲提示一致；同名同位置的兩台機器用實際格子判斷模組在哪台；Bag 變更時開著的視窗立即更新，並說明 Bag 模組沒被採用的原因；提示訊息的標題縮小。
    - **對第 20 步的影響：** 打包時要一併放入 `Textures/Items/` 和 `Localization/` 兩個資料夾。

## Step 19 — 串接求解（開始、停止、即時更新）

File(s)：`MachineGridPlanner.Mod/UI/OptimizerWindow.cs`、`MachineGridPlanner.Mod/MachineGridPlannerMod.cs`
Module/interface：沿用前面的介面：`CandidatePool.Build` → `ParallelSearch.Start` → 用 `ResultPresenter` 更新畫面。

- 只能在遊戲內驗證：求解、停滯判斷、取消都已在 Step 9–11 用 `TaskBackgroundRunner` 測過，這一步只換成遊戲的 runner 並串上視窗，所以用下面的手動清單驗證。
- 錯誤處理：例外只在以下幾處 catch：按鈕 callback、`onFinished`、快捷鍵處理。完整訊息寫進 ModLog，並顯示在狀態列。
- 手動驗證情境 6、7、9：
  - 求解時遊戲 FPS 不下降，用 F8 的 FPS 顯示或外部工具量測。
  - 停滯倒數條會動；找到更好的解時歸零重新計時。
  - 停滯到期、按停止、關掉視窗，三種情況都會停下來。
  - 用 F8 停用模組時，背景搜尋跟著停止。
  - 遊戲內求解和第 9 步的效能基準一致：用 `golden/bench.json` 的 3 個情境（同樣的模組池和設定），在遊戲裡經由 `ModBackgroundRunner` 跑 10 秒，結果要達到和第 9 步相同的標準（目標達成、最大化的屬性達到網站中位數的 98%）。
  - 若遊戲內明顯比測試環境慢，在這一步調整 `StallWindow` 和 worker 數。

## Step 20 — 打包與發布到 Steam 工作坊

File(s)：`build/package.sh`、`build/workshop.vdf.template`、`MachineGridPlanner.Mod/preview.png`、`tools/icons/draw_preview.py`、`README.md`。（原本規劃 Windows 的 `package.ps1`；實際上建置一直在 Linux 上做，所以改成 bash，Windows 那端只負責跑 steamcmd。）網站 repo 不由本計畫修改；要不要在網站的 README 連到工作坊頁面，由使用者自己決定
Module/interface：`package.sh` 建置 Release，把 manifest、兩個 DLL、`Textures/Items/`、`Localization/` 和 `preview.png` 放進 `dist/MachineGridPlanner/`；Mod DLL 太小（沒有遊戲 DLL 建出的空殼）或預覽圖超過 1 MB 都會拒絕打包。

- 這一步是打包與發布，不改變任何功能，所以沒有新的測試。
- 發布前必須先完成 Context 的授權確認。
- 依官方文件「Publishing with steamcmd」上傳：第一次發布不填 `publishedfileid`，之後更新時填上。
- 手動驗證：用另一個 Steam 帳號或另一台電腦訂閱，啟用並重開遊戲，跑一次第 17–19 步的手動清單。

---

## Verification

```bash
# Core (Step 4–14; runs on Linux; golden/ and machine-rules.json are frozen data, never regenerated)
cd ~/ps-assembler
dotnet test MachineGridPlanner.Core.Tests --filter "Category!=Bench"
dotnet test MachineGridPlanner.Core.Tests --filter "Category=Bench"   # benchmark, run manually

# Mod (Step 15–20; Windows with the game installed)
set PS_MANAGED_DIR=...\Probably Stolen_Data\Managed
dotnet build ~/ps-assembler -c Release
# In game: F8 → mod-scan machine_grid_planner, then the manual checklists of Step 17–19
```

The diagrams render with `java -DPLANTUML_LIMIT_SIZE=8192 -jar ~/plantuml.jar -tpng diagrams/*.puml`. The layout design and the wireframe come from `tools/diagrams/gen_design.py` and `gen_wireframe.py` (draw.io): `python3 tools/diagrams/gen_design.py <out>.drawio`, then `xvfb-run -a drawio --export`.

## Critical Files

**Added or changed:** only this repo. Nothing in it reads or changes the website repo.

**Porting references** (website source, read only by whoever translates it to C#; no tool or test depends on it):

- `grid-optimizer/src/components/SaveFileImporter.tsx`（模組解析：`getShapeFromData` 和模組迴圈）

- `grid-optimizer/src/solver/engine.ts`（搜尋與分層計分；第 1032 行同形狀互換、第 1485 行跨盤面借用，留給之後的多台模式）
- `grid-optimizer/src/solver/stall.ts`、`grid-optimizer/src/solver/parallel.ts`（停滯判斷、`PRESETS`）
- `grid-optimizer/src/hooks/useOptimizer.ts`（`calculateBoardStats` 第 229 行、`initializeBoard` 第 180 行、`isSpecialModule` 第 723 行）
- `grid-optimizer/src/utils.ts`、`grid-optimizer/src/constants.ts`、`grid-optimizer/src/machineDefaults.ts`、`grid-optimizer/src/saveImport.ts`
- 官方模組文件：github.com/dragonpan2/probably-stolen-modding `ModdingGuide.md`（Background work、Custom UI、Machine Windows、Saving Mod Data、Capabilities and the Scanner、Steam Workshop 各節）
