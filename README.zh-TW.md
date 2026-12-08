# Machine Grid Planner

[English](README.md) · **繁體中文**

*Probably Stolen* 的遊戲內模組最佳化工具：用遊戲官方的模組載入器，透過 Steam 工作坊發布。在遊戲裡挑模組、對著機器按一個鍵，就能算出最好的擺法，不再需要存檔、匯入網站、再匯出回遊戲。

規則和計分移植自既有的 *Probably Stolen* 模組最佳化網站。網站程式算出的對照資料在 2026-12-08 一次性匯出到 `golden/` 和 `MachineGridPlanner.Core/Data/machine-rules.json` 後就凍結，C# 版必須和它逐項相同。本 repo 不依賴任何網站程式，自己就是規則的標準，網站之後的改動不會自動帶過來。

## 狀態

功能已完成並在遊戲 0.46D 實測，尚未發布到 Steam 工作坊：發布前要先取得計分規則原作者的同意（原程式沒有授權條款，見下方〈發布〉）。計畫在 [`docs/plans/20261208-ingame-optimizer-steam-mod/`](docs/plans/20261208-ingame-optimizer-steam-mod/plan.md)，進度看該資料夾的 `tasks.md`。

## 怎麼用

- **加入 Bag：** 滑鼠停在模組上按滾輪（或備用鍵 M，可在遊戲的按鍵設定改）。再按一次移出。框選多個物品後按滾輪，會一次全部加入。
- **開啟最佳化：** 滑鼠停在機器上、機器視窗的空格子或標題列上按滾輪。
- **設定：** 每項屬性選自動、目標或關閉，可設目標 % 和優先順序。設定依機器種類保存，所有存檔共用。
- **鎖定：** 點盤面上的模組或清單的「鎖定」，讓它一定留在這台機器裡。
- **縮小：** 標題列 ✕ 旁的按鈕把視窗縮成只有盤面的半透明版面，可以疊在機器視窗上照著擺。
- **只顯示：** 模組不會搬動任何物品。Bag 和鎖定跟著存檔，睡覺存檔時一起保存。
- 介面跟著遊戲語系，支援英文和中文。

## 結構

| 路徑 | 內容 |
|---|---|
| `MachineGridPlanner.Core/` | 純邏輯，`netstandard2.1`。不參照遊戲、不開執行緒 |
| `MachineGridPlanner.Core.Tests/` | xUnit 測試，`net8.0`，在 Linux 上也能跑 |
| `MachineGridPlanner.Mod/` | 遊戲內的部分，參照遊戲的 DLL |
| `golden/` | 從網站一次性匯出、凍結的對照資料（解析、盤面數值、形狀方向、效能基準） |
| `tools/diagrams/` | 產生版面設計圖和線框圖的腳本（draw.io） |
| `tools/icons/` | 畫標題列圖示和工作坊預覽圖的腳本 |
| `build/` | 打包腳本和工作坊描述檔範本 |
| `docs/` | 計畫、遊戲 API 實測結論 |
| `scratch/` | 暫存檔，不提交 |

## 建置

需要 .NET 8 SDK。沒有裝在系統上的話，可以用官方的 [dotnet-install.sh](https://dot.net/v1/dotnet-install.sh) 裝在 repo 裡（`.dotnet/` 不會提交）：

```bash
bash dotnet-install.sh --channel 8.0 --install-dir .dotnet --no-path
export DOTNET_ROOT=$PWD/.dotnet PATH=$PWD/.dotnet:$PATH

dotnet build
dotnet test MachineGridPlanner.Core.Tests --filter "Category!=Bench"
```

`MachineGridPlanner.Mod` 要參照遊戲本身的 DLL，所以要在裝了遊戲的 Windows 電腦上設定 `PS_MANAGED_DIR`，指到 `...\Probably Stolen_Data\Managed`。沒設定時，這個專案只會建出空的 DLL，Core 和測試照常建置。

## 平台限制

依官方模組文件（[dragonpan2/probably-stolen-modding](https://github.com/dragonpan2/probably-stolen-modding)），2026-12-10 的遊戲更新起：

- 不能自己開執行緒。背景工作改用 `ModHelper.RunInBackground`。
- 不能用反射存取遊戲以外的型別，也不能用原生程式或動態載入的程式碼。
- 遊戲內建的函式庫（例如 `Newtonsoft.Json`、`0Harmony`）不能自己另附一份。

## 發布

```bash
PS_MANAGED_DIR=/path/to/Probably\ Stolen_Data/Managed build/package.sh
```

產出 `dist/MachineGridPlanner/`：`manifest.xml`、兩個 DLL、`Textures/Items/`、`Localization/` 和 `preview.png`。沒有遊戲 DLL 建出的空 DLL 會被拒絕。預覽圖由 `python3 tools/icons/draw_preview.py` 產生。

上傳依官方文件〈Publishing with steamcmd〉，在有遊戲的 Windows 電腦上：

1. 把 `dist/MachineGridPlanner` 複製到 Windows，複製 `build/workshop.vdf.template` 成 `machine_grid_planner.vdf`，把 `{{CONTENT_FOLDER}}` 換成那個資料夾的完整路徑（反斜線要寫兩次），`{{CHANGE_NOTE}}` 換成這版的說明。
2. `steamcmd +login <帳號> +workshop_build_item "C:\path\to\machine_grid_planner.vdf" +quit`
3. steamcmd 會把新項目的 id 寫回 `publishedfileid`。保留這個檔，之後更新用同一個檔再跑一次。範本預設 `visibility` 為 `2`（隱藏），測試完再改成 `0`（公開）。
