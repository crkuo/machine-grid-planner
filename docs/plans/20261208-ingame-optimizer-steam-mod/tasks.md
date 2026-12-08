# Tasks：遊戲內單機最佳化（Steam 模組）

## Step 0 — 實測遊戲 API 與平台邊界（spike，不屬於 TDD）
- [x] a：確認遊戲是 Mono 還是 IL2CPP，記下 Managed 資料夾的路徑
- [x] b：記下遊戲內建 Newtonsoft.Json 的版本
- [x] c：用 F9 debug 按鈕印出 GameItem 的欄位（uniqueId、identifier、形狀、標籤、上層容器）
- [x] d：用 `MachineHelper.GetModuleInv` 讀出機器內模組的格位、方向和擴充階段，和網站匯入同一個存檔的結果比對
- [x] e：同時開 1、2、4、8 個 `RunInBackground` 純計算工作，各自計時
- [x] f：用 `mod-scan` 確認讀 CPU 核心數會不會被擋
- [x] g：實測滾輪按下、M 不會觸發遊戲本身的操作（程式碼已查過，見 `docs/game-api.md`）
- [x] h：用 `CustomUIManager` 做 7×5 彩色盤面的雛形
- [x] i：最小模組 `mod-scan` 不需要任何權限
- [x] 把以上結論寫進 `docs/game-api.md`，判斷要不要繼續

## Step 1 — 建立 .NET 專案骨架（不加功能）
- [x] 安裝 .NET 8 SDK（8.0.428，用官方 `dotnet-install.sh` 裝在不提交的 `.dotnet/`）
- [x] 建 `MachineGridPlanner.sln`、三個 csproj、`Directory.Build.props`、`.gitignore`
- [x] `dotnet build` 成功（0 警告、0 錯誤），`dotnet test` 跑 0 個測試、結束碼 0；`golden/` 會複製到測試的輸出資料夾

## Step 2 — 從網站一次性匯出對照資料（已完成，網站不改動）
- [x] 匯出時直接執行網站的程式（網站自己的 Vite、原封不動的 `SaveFileImporter.tsx`），網站 repo 沒有改動
- [x] 撤回先前在網站 repo 做的抽函式改動
- [x] 匯出用的工具用完即刪，本 repo 不留任何讀網站的程式

## Step 3 — 凍結的對照資料（已完成）
- [x] `golden/orientations.json`、`decode.json`（2,011 筆）、`decode-save.json`（182 個模組 + 36 個看起來像模組的物品）、`board-stats.json`（300 個盤面）
- [x] `golden/bench.json`：3 個情境的網站成績（各 3 次 × 10 秒）
- [x] `MachineGridPlanner.Core/Data/machine-rules.json`：12 種機器、49 種模組、封鎖格、41 個物品名稱
- [x] 連跑兩次輸出逐位元組相同；之後不再重新產生

## Step 4 — ModuleShapes
- [x] Red：`OrientationsMatchGolden`
- [x] Green：移植 `SHAPE_DEFINITIONS` 和產生方向的邏輯
- [x] Refactor：方向在靜態建構時算好一次

## Step 5 — ItemSnapshot 與 ModuleDecoder
- [x] Red：`DecodeMatchesGolden`、`IsModuleRejectsChemModules`
- [x] Green：照網站 `SaveFileImporter.tsx` 的模組解析移植
- [x] Refactor：顏色、形狀、效果的判斷各寫成私有方法

## Step 6 — MachineRules（含資料產生腳本）
- [x] Red：預設值、機器專屬模組的放置規則、各擴充階段的封鎖格與 Evaporator
- [x] Green：C# 端讀 `Data/machine-rules.json`（已產出）
- [x] Refactor：`ITEM_NAMES` 也改從 `MachineRules` 取

## Step 7 — BoardStatsCalculator
- [x] Red：`MatchesGoldenBoards`（300 個盤面）
- [x] Green：移植 `calculateBoardStats`、`computeItemStats`、`roundStat`
- [x] Refactor：每種位置效果各寫一個方法；profile 確認不配置新的記憶體

## Step 8 — ObjectiveSettings 與 Objective
- [x] Red：目標比最大化優先、依優先順序比、Off 不計分、平手時的次要條件、JSON 存讀一致
- [x] Green：移植分層計分（只處理一個盤面）
- [x] Refactor：加分常數集中放在 `Objective`

## Step 9 — SearchSession（單盤面搜尋）
- [x] Red：同 seed 結果相同、版面永遠合法、小規模情境找得到已知最佳解、中途接著跑結果一致
- [x] Green：移植 engine.ts 的單盤面路徑和 `SearchTuning`
- [x] Refactor：拆掉、補回、互換各寫一個方法；亂數只用建構時給的 seed
- [x] Bench：`golden/bench.json` 的 3 個情境，目標達成、最大化的屬性達到網站中位數的 98% 以上（Release、5 次取中位數，見 plan.md）

## Step 10 — BestRecord 與 StallClock
- [x] Red：多執行緒同時送出時保留最高分；假時鐘下的停滯門檻與明顯進步的判斷
- [x] Green：移植 `createStallClock` 和 `significant`；`BestRecord` 用 lock
- [x] Refactor：停滯時間範圍做成 `StallWindow` 參數

## Step 11 — IBackgroundRunner 與 ParallelSearch
- [x] Red：取各 worker 的最高分、Stop 後 200 ms 內停下、停滯到期自動結束、進度經由主執行緒送出、單一 worker 結果固定
- [x] Green：實作 worker 迴圈，並輪流套用 `PRESETS`
- [x] Refactor：Core 裡沒有 Task、Thread、ThreadPool（用測試斷言）

## Step 12 — Bag 與 BagToggleRule
- [x] Red：編號遞增且不重用、再按一次是移出、不是模組時拒絕、保存位置、JSON 存讀一致
- [x] Green：實作
- [x] Refactor：移除只依 uid 或編號

## Step 13 — CandidatePool
- [x] Red：同一個 uid 只算一次、排除不能放的模組、保留並固定卡住的模組、M1/M2 標籤、用最新快照
- [x] Green：實作
- [x] Refactor：標籤產生寫成獨立方法

## Step 14 — ResultPresenter
- [x] Red：比較表、擺放清單的順序與座標、達成目標的文字
- [x] Green：實作
- [x] Refactor：數值格式化只寫在一處

## Step 15 — 模組進入點與載入（只能在遊戲內驗證）
- [x] 寫 manifest.xml、`MachineGridPlannerMod`、`ModBackgroundRunner`
- [x] `mod-scan` 不需要任何權限，也沒有 DEPRECATED 行（2026-12-08：第一次啟用時遊戲以完整規則審核，`trust=Match caps=none`；掃描報告全文沒存到，第 20 步發布前再跑一次 `mod-scan`）
- [x] 啟用並重開遊戲後，ModLog 有載入紀錄

## Step 16 — GameInventoryReader
- [x] Red：寫 `DumpCrossCheckTests`（遊戲 dump 和同一時間的存檔，都用 `ModuleDecoder` 解出來逐件比對；沒有檔案時 Skip）
- [x] Green：依 `game-api.md` 實作讀取，並加上 F9「Dump snapshots」按鈕
- [x] Refactor：遊戲的 API 名稱只出現在這個檔案
- [x] 用真實存檔跑一次對照，結果全部一致（2026-12-08：第 13 號存檔，遊戲內 dump 185 個模組、37 台機器，全部一致）

## Step 17 — 加入／移出 Bag（HoverTracker、InputWatcher、Toast、BagRepository）
- [x] 實作 HoverTracker、InputWatcher、Toast、BagRepository
- [x] 手動清單 1–7 全部通過（2026-12-08：1–4 通過；4a 的 M 鍵和 7 併入第 18 步的實測；5、6 在 811b42f 修正讀取時機後通過：睡覺存檔、重開讀檔，記錄為「Bag loaded: 41 modules」，視窗顯示我的 Bag (41)）

## Step 18 — 視窗與設定（OptimizerWindow、SettingsRepository）
- [x] 照 `layout-design.png` 實作視窗（遊戲內外觀待確認）
- [x] 實作 SettingsRepository
- [ ] 手動驗證情境 4、5
- [x] 使用者追加：點盤面鎖定、框選批次加入（遊戲內已確認）、縮小／放大與透明度、中英文語系
- [x] 遊戲內確認：縮小視窗的新尺寸與置中的滑桿、提示訊息標題、英文介面的欄寬（2026-12-08 使用者確認）

## Step 19 — 串接求解（開始、停止、即時更新）
- [ ] 串起 CandidatePool → ParallelSearch → ResultPresenter
- [ ] 例外只在 endpoint catch，訊息顯示在狀態列
- [ ] FPS 不下降，停滯、停止、關視窗、停用模組都會停下來
- [ ] 遊戲內跑 `bench.json` 的 3 個情境，達到第 9 步的標準；必要時調整 StallWindow 和 worker 數

## Step 20 — 打包與發布到 Steam 工作坊
- [ ] 確認原作者 repo 的授權允許重新散布，或取得同意（2026-12-08 查過：原 repo 和 Razboy20 的 fork 都沒有 LICENSE，`package.json` 也沒有 license 欄位，預設保留所有權利，需要使用者向原作者取得同意）
- [x] 寫 `build/package.sh`（改用 bash：建置本來就在 Linux 上做）、`build/workshop.vdf.template`、`preview.png`（`tools/icons/draw_preview.py` 產生）；套件包含 `Textures/Items/` 和 `Localization/`；manifest 加上 `<GameVersions>0.46D</GameVersions>`
- [x] 寫本 repo 的 README（網站 repo 不由本計畫修改）
- [ ] 用 steamcmd 上傳；用另一個帳號訂閱後跑一次第 17–19 步的清單

## Verification
- [ ] 本 repo 沒有任何讀取或改動網站 repo 的程式
- [ ] `dotnet test --filter "Category!=Bench"` 全部綠燈
- [ ] Bench 達到網站分數的 98% 以上
- [ ] 遊戲內 `mod-scan` 沒有任何權限，第 17–19 步的手動清單全部通過
