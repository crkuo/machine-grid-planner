# ps-assembler

*Probably Stolen* 的遊戲內模組最佳化工具：用遊戲官方的模組載入器，透過 Steam 工作坊發布。在遊戲裡挑模組、對著機器按一個鍵，就能算出最好的擺法，不再需要存檔、匯入網站、再匯出回遊戲。

規則和計分移植自既有的 *Probably Stolen* 模組最佳化網站。兩個 repo 互不依賴：網站算出的對照資料在 2026-12-08 一次性匯出到 `golden/` 和 `ModuleOptimizer.Core/Data/machine-rules.json` 後就凍結，C# 版必須和它逐項相同。從此本 repo 自己就是規則的標準，網站之後的改動不會自動帶過來。

## 狀態

規劃中。計畫在 [`docs/plans/20261208-ingame-optimizer-steam-mod/`](docs/plans/20261208-ingame-optimizer-steam-mod/plan.md)，進度看該資料夾的 `tasks.md`。

## 結構

| 路徑 | 內容 |
|---|---|
| `ModuleOptimizer.Core/` | 純邏輯，`netstandard2.1`。不參照遊戲、不開執行緒 |
| `ModuleOptimizer.Core.Tests/` | xUnit 測試，`net8.0`，在 Linux 上也能跑 |
| `ModuleOptimizer.Mod/` | 遊戲內的部分，參照遊戲的 DLL |
| `golden/` | 從網站一次性匯出、凍結的對照資料（解析、盤面數值、形狀方向、效能基準） |
| `tools/diagrams/` | 產生版面設計圖和線框圖的腳本（draw.io） |
| `docs/` | 計畫、遊戲 API 實測結論 |
| `scratch/` | 暫存檔，不提交 |

## 建置

需要 .NET 8 SDK。沒有裝在系統上的話，可以用官方的 [dotnet-install.sh](https://dot.net/v1/dotnet-install.sh) 裝在 repo 裡（`.dotnet/` 不會提交）：

```bash
bash dotnet-install.sh --channel 8.0 --install-dir .dotnet --no-path
export DOTNET_ROOT=$PWD/.dotnet PATH=$PWD/.dotnet:$PATH

dotnet build
dotnet test ModuleOptimizer.Core.Tests --filter "Category!=Bench"
```

`ModuleOptimizer.Mod` 要參照遊戲本身的 DLL，所以要在裝了遊戲的 Windows 電腦上設定 `PS_MANAGED_DIR`，指到 `...\Probably Stolen_Data\Managed`。沒設定時，這個專案只會建出空的 DLL，Core 和測試照常建置。

## 平台限制

依官方模組文件（[dragonpan2/probably-stolen-modding](https://github.com/dragonpan2/probably-stolen-modding)），2026-12-10 的遊戲更新起：

- 不能自己開執行緒。背景工作改用 `ModHelper.RunInBackground`。
- 不能用反射存取遊戲以外的型別，也不能用原生程式或動態載入的程式碼。
- 遊戲內建的函式庫（例如 `Newtonsoft.Json`、`0Harmony`）不能自己另附一份。
