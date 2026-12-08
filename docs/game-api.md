# 遊戲 API 實測結果（計畫第 0 步）

遊戲版本 0.46D（Steam build 26525552），2026-12-08 查。來源：

- 官方模組文件 `dragonpan2/probably-stolen-modding` 的 `ModdingGuide.md` 和範例模組 `LearnerMod`。
- 反編譯遊戲的 `Assembly-CSharp.dll`。反編譯出來的程式碼只放在本機 `scratch/game/`，不提交；這份文件只記結論和 API 名稱。

狀態：✅ 已確認　🔶 讀程式碼確認、還要在遊戲內實測　⏳ 還沒查

## 第 0 步檢查表

| # | 項目 | 狀態 | 結論 |
|---|---|---|---|
| a | Mono 或 IL2CPP | ✅ | **Mono**。遊戲資料夾有 `MonoBleedingEdge/` 和 `Probably Stolen_Data/Managed/`，沒有 `GameAssembly.dll`。模組直接參照 `Managed/` 裡的 DLL 編譯。 |
| b | Newtonsoft.Json 版本 | ✅ | 遊戲內建 **13.0.2**（另有 Harmony 2.4.2）。Core 參照 13.0.x、編譯時不複製。 |
| c | 物品欄位 | 🔶 | 見下方「物品」。 |
| d | 機器內模組的格位、擴充階段 | 🔶 | 見下方「機器的模組格子」。 |
| e | `RunInBackground` 能否平行 | 🔶 | 每次呼叫各開一個 `Task.Run`，應該能平行；實際加速要在遊戲內量。 |
| f | 讀 CPU 核心數是否通過掃描 | ⏳ | 要在遊戲內跑 `mod-scan`。 |
| g | Alt+左鍵 會不會讓遊戲拿起物品 | ✅（衝突） | **會衝突**：左 Alt 是遊戲的「快速移到倉庫」，Alt+點擊會把物品搬走。另外 **O 是「顯示操作提示」**。見下方「按鍵」。 |
| h | `CustomUIManager` 能否畫盤面 | 🔶 | 有 `BeginGrid(columns, cellWidth, cellHeight)`、`AddImage`、`BeginPanel(..., id)`，元素可以 `SetImageColor`、`SetText`、`SetTooltip`。7×5 彩色格子應該做得到，跨格模組和格子上的 #標籤要做雛形確認。 |
| i | 最小模組的 `mod-scan` | ⏳ | 要在遊戲內跑。 |

## 模組的形式

- 一個模組是一個資料夾：`manifest.xml` 加上 DLL。本機開發放在遊戲資料夾的 `Mods/<名稱>/`；工作坊的模組由 Steam 下載，載入器兩邊都會掃。
- `manifest.xml` 必填：`ID`、`Name`、`Author`、`ModVersion`、`Description`、`GameVersions`、`Prerequisites`、`Assemblies`、`Capabilities`。
- 進入點實作 `IMod`：`Init(ModManifest)`、`OnEnable()`、`OnDisable()`。記錄用 `new ModLog(manifest)`。
- 開發工具：遊戲資料夾放一個空的 `dev.txt` 後重開，F8 是主控台（可下 `mod-scan`），F9 是除錯選單，模組可以加自己的按鈕（`ModHelper.AddDebugFunction`）。
- 遊戲的記錄檔：`%USERPROFILE%\AppData\LocalLow\Questing Goose Studio\Probably Stolen\Player.log`。另有 `mod-audit.log` 記錄每次載入了哪些模組、核准狀態和宣告的權限。

## 物品（`GameItem`）

| 需要的資料 | API |
|---|---|
| uid | `uniqueId`（**int**；0 代表還沒指派） |
| 種類 | `identifier`（例如 `system_module_fineness`） |
| 名稱 | `name`、`GetDisplayName()` |
| 標籤 | `state.dict`：`Dictionary<string, TagState>`；`IsTag(key)`、`GetTagReadonly(key)` |
| 單一標籤的值 | `TagState`：`identifier`、`valueString`、`valueInt`、`valueBool`、`valueEnabled`（另有 float、long、double） |
| 形狀（未旋轉） | `shape`：`width`、`height`、`GetLocal(x, y)` |
| 在格子裡的形狀 | `modifiedShape`：`minX`、`minY`（左上角）、`orientation`、`flipped`、`Get(globalX, globalY)`（1 代表佔用） |
| 所在位置 | `parentInventory` → `GetParentItem()`，一路往上可以組出路徑 |

存檔裡的 `_keys` / `_values` 就是 `state.dict` 序列化的結果，所以 `ItemSnapshot` 直接從 `state.dict` 抄，不用改 `ModuleDecoder`。卡住的模組用 `MODULE_STUCK_TAG` 判斷，和網站相同。

## 機器的模組格子

- `MachineHelper.GetModuleInv(machine)` 回傳 `GameGridInventory`；`childItems` 是格子裡的物品。**注意：** 它把 `GetBodyStorage(item, 1)` 直接轉型成 `GameGridInventory`，對第二個儲存格不是格子的物品會丟 `InvalidCastException`（第 15–17 步實測，F9 dump 走訪所有物品時發生）。模組改用 `MachineHelper.GetBodyStorage(item, 1) as GameGridInventory`。
- 每件物品佔的格子：在 `modifiedShape.minX..maxX`、`minY..maxY` 範圍內，`modifiedShape.Get(x, y) != 0` 的格子。這樣直接得到 `PlacedSnapshot.Cells`，不用自己算旋轉。
- 擴充階段：機器的標籤 `MODULE_UPGRADE_STAGE_INT`（0、1、2）。格子本身的形狀在 `GameGridInventory.inventoryShape`。遊戲用的三組封鎖格（`"1"` 代表封鎖）：
  - 階段 0：`10000010001000001110000010001000001`（封鎖 0、6、10、16、17、18、24、28、34）
  - 階段 1：`10000010000000000000000000001000001`（封鎖 0、6、28、34）
  - 階段 2：全開

  和 `machine-rules.json` 從網站匯出的封鎖格完全一致。
- 機器運作中，格子會被鎖住（`LOCKED_WORKING_TAG`）；我們只讀不改，不受影響。

## 滑鼠停在哪個物品上

遊戲自己用 `RenderHandler.RaycastElement<GameItem>(Input.mousePosition)` 找滑鼠下的物品（公開的靜態方法，快速移動的處理就是這樣做）。按快捷鍵當下呼叫一次就好，不用等說明框出現。這是讀取遊戲型別，不需要申請權限；要在 `mod-scan` 確認。

備用做法：`ModHook.OnCreateTooltipEarly` / `OnCreateTooltipLate`（參數 `RichTextBuilder, GameItem`），遊戲建立物品說明框時觸發，記下最後一個物品。

## 按鍵

遊戲預設綁定（`KeyBindHelper`，玩家可以在選項裡改）：

| 鍵 | 用途 |
|---|---|
| E / Q | 旋轉 |
| F、滑鼠中鍵 | 翻面 |
| R | 重設方向 |
| 滑鼠右鍵 | 次要點擊 |
| Delete | 丟棄 |
| S | 排序選單 |
| 左 Ctrl | 快速移到背包 |
| 左 Shift | 快速移到展示櫃 |
| **左 Alt** | **快速移到倉庫** |
| P | 釘選模式 |
| K | 開啟選項 |
| **O** | **顯示操作提示** |
| Space | 下一句對話 |
| B | 叫下一位客人 |

另外拖曳時按住 Alt 是「只拿一個」、Shift 是「拿一半」。快速移動的做法是：按住修飾鍵（Ctrl、Shift、Alt）再點物品，放開滑鼠時把物品移走；所以 **Ctrl、Shift、Alt 加左鍵都已經有用途**。

遊戲程式碼裡完全沒出現的按鍵：**M、N、J、I、U、W**，以及 F1、F3–F7、F10–F12（F8、F9 是開發工具）。

**滾輪按下（建議）：** 滑鼠中鍵綁的是 `flip_item_alt`（翻面），只在**拖曳物品時**有作用（`ItemMouseDragHandler` 的拖曳分支）；沒拿著東西時，遊戲對中鍵沒有任何反應。所以「沒拿東西時，滑鼠停在物品上按滾輪」是空著的，也不會打開任何選單。偵測用 `KeyBindHelper.GetKeyDown(KeyBindHelper.FLIP_ITEM_ALT)`，並略過 `ItemMouseDragHandler.current.IsDraggingItem` 為 true 的時候（那時是翻面）。玩家若把翻面改綁到別的鍵，我們的操作也跟著那個鍵。中鍵已經被翻面用掉，不能再當成模組自己的按鍵設定（設定時會被拒絕），所以另外提供一個可改的鍵盤按鍵當備用。

**Ctrl+右鍵（候選）：** 右鍵（`secondary_click`）在物品上會打開物品選單，判斷時不看 Ctrl、Shift、Alt 有沒有按著，所以 Ctrl+右鍵 一樣會打開選單；遊戲裡沒有其他地方用到 Ctrl+右鍵。選單有公開的關閉方法 `ItemContextHandler.current.Stop()`，模組偵測到 Ctrl+右鍵 後可以把它關掉（呼叫遊戲的公開方法，不用 Harmony）。要在遊戲內確認：選單會不會閃一下、關掉的時機（要在遊戲開選單之後，例如下一幀）。偵測右鍵要用 `KeyBindHelper.GetKeyDown(KeyBindHelper.SECONDARY_CLICK)`，玩家改了右鍵的綁定也跟得上。

模組可以用 `ModHelper.AddGameOptionKeyBind(modId, ModHelper.OPTION_SECTION_KEYBIND, ...)` 把自己的快捷鍵放進遊戲的按鍵設定，玩家可以改鍵；限制是不能綁 Escape 和滑鼠左鍵，也不能和其他按鍵設定重複。輪詢時要略過 `KeyBindHelper.SuppressHotkeys` 為 true 的時候（玩家正在設定按鍵）。

## 背景工作

- `ModHelper.RunInBackground(modId, Action<CancellationToken> work, Action onFinished = null) → bool`：每次呼叫用一個 `Task.Run`，所以多次呼叫會在執行緒池上平行跑。模組沒在執行時回傳 false，什麼都不做。
- **`onFinished` 只在 `work` 正常結束、而且沒被取消時才會排到主執行緒。** `work` 丟出例外時，遊戲記一行錯誤就結束，不呼叫 `onFinished`；被取消時也不呼叫。
- `ModHelper.RunOnMainThread(modId, action)`：排進主執行緒佇列，每幀最多處理 256 個。
- 不能自己開執行緒、計時器、`Task.Run`（12/10 起拒絕）。

**對第 11 步的影響（已修正，見 plan.md 第 11 步）：** `ParallelSearch` 原本靠 `onFinished` 數「結束的 worker」，worker 一旦丟例外或被取消，`Finished` 永遠不會變成 true。要改成 worker 自己在結束時（`finally`）記錄已結束，例外也記下來，由 `Poll` 回報給視窗；`IBackgroundRunner.Run` 也要回傳 bool。測試用的 `TaskBackgroundRunner` 要照遊戲的行為：例外或取消時不呼叫 `onFinished`。

## 存資料

- Bag（每個存檔一份）：`ModHelper.SetModData(modId, key, string)` / `GetModData(modId, key, fallback)`。跟著存檔每晚寫入；主選單時寫入無效。**讀取要等 `ModHook.OnGameLoadedEarly`**：官方文件說從 `OnGameLoadedInit` 起就能讀，但遊戲在 `PlayerStore.LoadGame` 裡先觸發 `OnGameLoadedInit`、之後才 `ES3.LoadInto("playerStore")`，所以在 Init 讀到的是空的（實測：睡覺後 Bag 變成 0，存檔裡其實有）。`OnGameLoadedEarly` 在讀檔之後觸發；新遊戲另有 `OnNewGameStarted`。
- 設定（所有存檔共用）：`ModHelper.WriteModDataFileText(modId, relativePath, text)` / `ReadModDataFileText`，寫在存檔資料夾下模組自己的資料夾，不需要 `files` 權限。

## 視窗

- `CustomUIManager.Window(id, title, layer)` 開始一個視窗，鏈式加元件後 `Show()`；`UseMachineryStyle()` 可以做出機器視窗的外觀。
- 版面：`BeginRow`、`BeginColumn`、`BeginPanel(width, height, ..., id)`、`BeginGrid(columns, cellWidth, cellHeight, spacing)`、`BeginScroll`、`BeginTabs` / `BeginTab`。
- 元件：`AddLabel`、`AddHeader`、`AddButton`、`AddImage`、`AddToggle`、`AddSlider`、`AddInput`、`AddDropdown`、`AddProgressBar` 等，帶 `id` 的元件之後可以用 `window.Get(id)` 更新（`SetText`、`SetImageColor`、`SetProgress`、`SetTooltip`、`SetVisible`）。
- 場景圖層上的視窗會隨場景銷毀，需要時在 `ModHook.OnGameLoadedNormal` 之後重建。

## 第 0 步遊戲內實測（2026-12-08，0.46D，Ryzen 7 9800X3D）

用拋棄式測試模組（`scratch/spike-mod/`，不提交）在遊戲內跑。

- **c 物品資料 ✅：** 滑鼠停在模組上按鍵，`RaycastElement<GameItem>` 0.1–0.3 ms 就拿到物品。`uniqueId`、`identifier`、名稱、`shape`、`modifiedShape`、`state.dict` 全部讀得到；標籤的名稱與值和存檔一致（例如 `BONUS_PERCENTAGE_PERFORMANCE_INT` int=45），`ModuleDecoder` 不用改。名稱是遊戲原文（存檔是簡體，例如「超频模组」），不是翻譯模組顯示的繁體。路徑 `parentInventory` 一路往上可得「3D打印机#11188 < 超科技儲藏區#55511」。
- **d 機器 🔶：** 機器裡的模組讀得到，路徑也指出所在機器。但滑鼠停在**機器視窗**的空白處（不是某個模組）時，`RaycastElement<GameItem>` 回傳空：命中的是視窗本身，不是物品。改用命中節點的 `FindParentWindow().parentItems` 找出視窗所屬的機器，第二輪實測確認。
- **e 平行 ✅：** 同一份純計算工作，同時開 1、2、4、8 個 `RunInBackground`，牆上時間都是 360 ms 左右（每個工作 350 ms），也就是 8 個工作真的同時跑在不同核心上。
- **f CPU 核心數 ✅：** `Environment.ProcessorCount` 和 `SystemInfo.processorCount` 都是 16。模組啟用時遊戲的掃描結果是 `caps=none`、`trust=Match`，也就是用到的東西都不需要權限；第二輪讓模組自己呼叫 `ModSecurityDebug.Scan`（就是 `mod-scan` 的內容），結果 `declared: none`、`detected: none`、「manifest covers everything detected」。
- **g 按鍵 ✅：** 沒拿東西時按滾輪、按 M 都只觸發我們的偵測；拿著物品時按滾輪，`IsDraggingItem` 為 true（照常翻面，我們略過）。
- **h 視窗 ✅（做法已定）：** `UseMachineryStyle()` 的視窗和遊戲機器視窗外觀一致，`BeginGrid(7, …)` 排出 7×5 格、格內 `#n` 標籤置中。但**面板**（`BeginPanel`）的底圖是深色，`SetImageColor` 是相乘，染出來的顏色暗而髒；**無底圖的圖片**（`AddImage(null)`）染色後顏色準確鮮明。所以盤面的彩色格子用圖片，或在 `CurrentContainer` 底下直接放 `UnityEngine.UI` 的 Image（可以把跨格的模組畫成一整塊）。`UnityEngine.UI` 屬於免權限的命名空間。
- **i 掃描 ✅：** 同上，測試模組用到的所有東西（`RunInBackground`、`RaycastElement`、`EventSystem.RaycastAll`、自己的 `MonoBehaviour` 加 `DontDestroyOnLoad`、`Stopwatch`、`ModHelper` 的檔案讀寫、`CustomUIManager`）都不需要權限。`mod-scan` 只把結果印在 F8 主控台，不寫進記錄檔。
- **d 機器（第三輪）：** 滑鼠停在**儲藏區裡的機器物品**上按 M，`GetModuleInv` 直接讀到模組格子（機器視窗沒開也可以）：格子形狀 `inventoryShape` 裡 `1` 是封鎖格，模組佔的格子算得出來（例如警報器的發射模組佔 (1,0)–(1,3)）。警報器沒有 `MODULE_UPGRADE_STAGE_INT` 標籤（讀成 -1），封鎖格要以 `inventoryShape` 為準，不能只靠擴充階段。滑鼠停在**機器視窗**的空白格或標題列時，`RaycastElement<GameItem>` 是空的，但命中節點的 `TreeNodeRender.FindParentWindow().parentItems` 就是那台機器（第四輪：3D 打印機 #7807）；儲藏區這類非機器視窗的 `parentItems` 是空的。所以找「滑鼠下的機器」的順序是：先看命中的物品本身有沒有模組格子，沒有就看命中節點所在視窗的 `parentItems`。
- **d 和存檔比對 ✅：** 3D 打印機 #7807 的 7 個模組，遊戲內讀到的 `minX`、`minY`、方向、翻面，和第 13 號存檔（第 118 天）完全相同。
- **擴充階段要從 `state.dict` 讀：** 打印機的 `MODULE_UPGRADE_STAGE_INT` 值是 2，但這個標籤是**停用**的（`valueEnabled=false`）。`GameItem.IsTag` 只認啟用中的標籤，所以會說沒有；網站和存檔則直接讀值。模組要和存檔一樣直接讀 `state.dict` 裡的值（`ItemSnapshot` 本來就這樣抄），不能用 `IsTag`。讀出的階段 2 對應全開的格子，和遊戲的 `inventoryShape` 一致。警報器沒有這個標籤，但它不是最佳化的對象。
- **留到第 17 步確認：** 跨格模組畫成一整塊（`CurrentContainer` 底下放 `UnityEngine.UI` 的 Image），以及中文字在我們視窗裡的字型（記錄裡有 `OfficeCodePro` 字型缺中文字的警告，來源還不確定）。

**第 0 步結論：繼續。** c、d 都讀得到資料；平行搜尋可以用多核心，worker 數可以依 `Environment.ProcessorCount` 決定；整個模組不需要申請任何權限；按鍵用滾輪加 M 備用。
