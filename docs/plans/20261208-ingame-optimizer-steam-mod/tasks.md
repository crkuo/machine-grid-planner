# Tasks：遊戲內單機最佳化（Steam 模組）

## Step 0 — 實測遊戲 API 與平台邊界（spike，不屬於 TDD）
- [ ] a：確認遊戲是 Mono 還是 IL2CPP，記下 Managed 資料夾的路徑
- [ ] b：記下遊戲內建 Newtonsoft.Json 的版本
- [ ] c：用 F9 debug 按鈕印出 GameItem 的欄位（uniqueId、identifier、形狀、標籤、上層容器）
- [ ] d：用 `MachineHelper.GetModuleInv` 讀出機器內模組的格位、方向和擴充階段，和網站匯入同一個存檔的結果比對
- [ ] e：同時開 1、2、4、8 個 `RunInBackground` 純計算工作，各自計時
- [ ] f：用 `mod-scan` 確認讀 CPU 核心數會不會被擋
- [ ] g：實測 Alt+左鍵 會不會讓遊戲拿起物品
- [ ] h：用 `CustomUIManager` 做 7×5 彩色盤面的雛形
- [ ] i：最小模組 `mod-scan` 不需要任何權限
- [ ] 把以上結論寫進 `docs/game-api.md`，判斷要不要繼續

## Step 1 — 建立 .NET 專案骨架（不加功能）
- [ ] 安裝 .NET 8 SDK
- [x] 建 `ModuleOptimizer.sln`、三個 csproj、`Directory.Build.props`、`.gitignore`（已寫好，還沒用 dotnet 驗證）
- [ ] `dotnet build` 成功，`dotnet test` 跑 0 個測試、綠燈

## Step 2 — 網站：把模組解析抽成純函式（重構，網站行為不變）
- [x] Red：在網站 repo 的 `tests/saveModuleDecode.test.mjs` 寫測試（透過 `tests/helpers/loadTs.mjs` 載入），涵蓋 8 種物品
- [x] Green：把解析程式搬進 `src/saveModuleDecode.ts`，`SaveFileImporter.tsx` 改成呼叫它
- [x] Refactor：只給模組解析用的 helper 跟著搬，不留重複的程式
- [x] 改動前的解析程式（取自 git）和新函式跑同一批 50,000 個隨機存檔物品：0 差異（這台沒有真實存檔，改用隨機比對）
- [x] 真實存檔（第 118 天，182 個模組、24 台機器）用重構前後的整段匯入流程各跑一次：模組和機器結果完全相同
- [x] `npm test`（16/16）、`npm run build` 通過；`npm run lint` 本來就有 146 個錯誤，改動後 138 個，新檔案 0 個
- [x] 既有的 `saveImport.test.mjs` 在 Node 20 跑不起來，改用 `loadTs.mjs` 載入

## Step 3 — 網站：產生對照測資（工具步驟，沒有產品功能）
- [ ] 在網站 repo 寫 `scripts/export-golden.mjs`（`--out ~/ps-assembler/golden`），產出 orientations、decode、board-stats 三份檔案
- [ ] 連跑兩次，輸出逐位元組相同

## Step 4 — ModuleShapes
- [ ] Red：`OrientationsMatchGolden`
- [ ] Green：移植 `SHAPE_DEFINITIONS` 和產生方向的邏輯
- [ ] Refactor：方向在靜態建構時算好一次

## Step 5 — ItemSnapshot 與 ModuleDecoder
- [ ] Red：`DecodeMatchesGolden`、`IsModuleRejectsChemModules`
- [ ] Green：照 `saveModuleDecode.ts` 移植
- [ ] Refactor：顏色、形狀、效果的判斷各寫成私有方法

## Step 6 — MachineRules（含資料產生腳本）
- [ ] Red：預設值、機器專屬模組的放置規則、各擴充階段的封鎖格與 Evaporator
- [ ] Green：在網站 repo 寫 `scripts/export-machine-rules.mjs`，產生 `Data/machine-rules.json`，C# 端讀這份檔案
- [ ] Refactor：`ITEM_NAMES` 也改從 `MachineRules` 取

## Step 7 — BoardStatsCalculator
- [ ] Red：`MatchesGoldenBoards`（300 個盤面）
- [ ] Green：移植 `calculateBoardStats`、`computeItemStats`、`roundStat`
- [ ] Refactor：每種位置效果各寫一個方法；profile 確認不配置新的記憶體

## Step 8 — ObjectiveSettings 與 Objective
- [ ] Red：目標比最大化優先、依優先順序比、Off 不計分、平手時的次要條件、JSON 存讀一致
- [ ] Green：移植分層計分（只處理一個盤面）
- [ ] Refactor：加分常數集中放在 `Objective`

## Step 9 — SearchSession（單盤面搜尋）
- [ ] Red：同 seed 結果相同、版面永遠合法、小規模情境找得到已知最佳解、中途接著跑結果一致
- [ ] Green：移植 engine.ts 的單盤面路徑和 `SearchTuning`
- [ ] Refactor：拆掉、補回、互換各寫一個方法；亂數只用建構時給的 seed
- [ ] Bench：在相同時間內達到網站分數的 98% 以上

## Step 10 — BestRecord 與 StallClock
- [ ] Red：多執行緒同時送出時保留最高分；假時鐘下的停滯門檻與明顯進步的判斷
- [ ] Green：移植 `createStallClock` 和 `significant`；`BestRecord` 用 lock
- [ ] Refactor：停滯時間範圍做成 `StallWindow` 參數

## Step 11 — IBackgroundRunner 與 ParallelSearch
- [ ] Red：取各 worker 的最高分、Stop 後 200 ms 內停下、停滯到期自動結束、進度經由主執行緒送出、單一 worker 結果固定
- [ ] Green：實作 worker 迴圈，並輪流套用 `PRESETS`
- [ ] Refactor：Core 裡沒有 Task、Thread、ThreadPool（用測試斷言）

## Step 12 — Bag 與 BagToggleRule
- [ ] Red：編號遞增且不重用、再按一次是移出、不是模組時拒絕、保存位置、JSON 存讀一致
- [ ] Green：實作
- [ ] Refactor：移除只依 uid 或編號

## Step 13 — CandidatePool
- [ ] Red：同一個 uid 只算一次、排除不能放的模組、保留並固定卡住的模組、M1/M2 標籤、用最新快照
- [ ] Green：實作
- [ ] Refactor：標籤產生寫成獨立方法

## Step 14 — ResultPresenter
- [ ] Red：比較表、擺放清單的順序與座標、達成目標的文字
- [ ] Green：實作
- [ ] Refactor：數值格式化只寫在一處

## Step 15 — 模組進入點與載入（只能在遊戲內驗證）
- [ ] 寫 manifest.xml、`ModuleOptimizerMod`、`ModBackgroundRunner`
- [ ] `mod-scan` 不需要任何權限，也沒有 DEPRECATED 行
- [ ] 啟用並重開遊戲後，ModLog 有載入紀錄

## Step 16 — GameInventoryReader
- [ ] Red：寫 `DumpCrossCheckTests`（遊戲 dump 和網站解析逐件比對；沒有檔案時 Skip）
- [ ] Green：依 `game-api.md` 實作讀取，並加上 F9「Dump snapshots」按鈕
- [ ] Refactor：遊戲的 API 名稱只出現在這個檔案
- [ ] 用真實存檔跑一次對照，結果全部一致

## Step 17 — 加入／移出 Bag（HoverTracker、InputWatcher、Toast、BagRepository）
- [ ] 實作 HoverTracker、InputWatcher、Toast、BagRepository
- [ ] 手動清單 1–7 全部通過

## Step 18 — 視窗與設定（OptimizerWindow、SettingsRepository）
- [ ] 照 `layout-design.png` 實作視窗
- [ ] 實作 SettingsRepository
- [ ] 手動驗證情境 4、5

## Step 19 — 串接求解（開始、停止、即時更新）
- [ ] 串起 CandidatePool → ParallelSearch → ResultPresenter
- [ ] 例外只在 endpoint catch，訊息顯示在狀態列
- [ ] FPS 不下降，停滯、停止、關視窗、停用模組都會停下來
- [ ] 3 種機器的結果和網站差距不超過 2%；必要時調整 StallWindow 和 worker 數

## Step 20 — 打包與發布到 Steam 工作坊
- [ ] 確認原作者 repo 的授權允許重新散布，或取得同意
- [ ] 寫 `package.ps1`、`workshop.vdf.template`、`preview.png`
- [ ] 寫本 repo 的 README；在網站 repo 的 README 加一行連到工作坊頁面
- [ ] 用 steamcmd 上傳；用另一個帳號訂閱後跑一次第 17–19 步的清單

## Verification
- [ ] `npm test && npm run lint && npm run build`（grid-optimizer）
- [ ] 重新產生 golden 和 machine-rules，`git diff --exit-code` 沒有差異
- [ ] `dotnet test --filter "Category!=Bench"` 全部綠燈
- [ ] Bench 達到網站分數的 98% 以上
- [ ] 遊戲內 `mod-scan` 沒有任何權限，第 17–19 步的手動清單全部通過
