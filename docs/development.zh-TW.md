# 開發說明

[English](development.md) · **繁體中文**

給建置和打包 Machine Grid Planner 的人看。玩家只需要看 [README](../README.zh-TW.md) 和[使用指南](user-guide.md)（英文）。

規則和計分移植自既有的 *Probably Stolen* 模組最佳化網站。網站程式算出的對照資料在 2026-12-08 一次性匯出到 `golden/` 和 `MachineGridPlanner.Core/Data/machine-rules.json` 後就凍結，C# 版必須和它逐項相同。本 repo 不依賴任何網站程式，自己就是規則的標準，網站之後的改動不會自動帶過來。

## 結構

| 路徑 | 內容 |
|---|---|
| `MachineGridPlanner.Core/` | 純邏輯，`netstandard2.1`。不參照遊戲、不開執行緒 |
| `MachineGridPlanner.Core.Tests/` | xUnit 測試，`net8.0`，在 Linux 上也能跑 |
| `MachineGridPlanner.Mod/` | 遊戲內的部分，參照遊戲的 DLL |
| `golden/` | 從網站一次性匯出、凍結的對照資料（解析、盤面數值、形狀方向、效能基準） |
| `tools/guide/` | 繪製使用指南的圖（draw.io）；`export.sh` 會重新產生到 `docs/images/` |
| `tools/icons/` | 畫標題列圖示和工作坊預覽圖的腳本 |
| `build/` | 打包腳本和工作坊描述檔範本 |
| `docs/` | 使用指南與其圖（`images/`）、遊戲 API 實測結論 |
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

## 打包與發布

```bash
PS_MANAGED_DIR=/path/to/Probably\ Stolen_Data/Managed build/package.sh
```

產出 `dist/MachineGridPlanner/`：`manifest.xml`、兩個 DLL、`Textures/Items/`、`Localization/` 和 `preview.png`。沒有遊戲 DLL 建出的空 DLL 會被拒絕。預覽圖由 `python3 tools/icons/draw_preview.py` 產生。

上傳依官方文件〈Publishing with steamcmd〉，在有遊戲的 Windows 電腦上：

1. 把 `dist/MachineGridPlanner` 複製到 Windows，複製 `build/workshop.vdf.template` 成 `machine_grid_planner.vdf`，把 `{{CONTENT_FOLDER}}` 換成那個資料夾的完整路徑（反斜線要寫兩次），`{{CHANGE_NOTE}}` 換成這版的說明。
2. `steamcmd +login <帳號> +workshop_build_item "C:\path\to\machine_grid_planner.vdf" +quit`
3. 本模組已發布為工作坊項目 `3852933363`，範本的 `publishedfileid` 已填好這個 id，所以跑同一個指令會更新該項目，不會另建新項目。範本的 `visibility` 為 `2`（隱藏），公開時改成 `0`。
