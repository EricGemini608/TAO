# 臺南開放資料 × AQI 整合分析平台（2026_WpfApp6 ver2 + 擴充）

以 C# / WPF / .NET 8 開發的桌面應用程式。第一頁完整移植 GitHub `chendh/2026_WpfApp6` **ver2** 的 AQI 空氣品質查詢功能；第二頁為擴充功能：即時讀取臺南市政府開放資料平台的三筆 CSV，以 LiveCharts2 視覺化，並可將選取的資料列另存為 CSV。

## 一、開啟與執行

1. 以 Visual Studio（2022 17.8 以上／2026）開啟 `TainanOpenData_AQI.sln`。
2. 確認已安裝「.NET 桌面開發」工作負載與 **.NET 8 SDK**。
3. 按 `F5` 執行（Startup project 為 `src\TainanOpenData.App`）。

若不想開 Visual Studio，也可在方案資料夾下執行：

```
dotnet build TainanOpenData_AQI.sln
src\TainanOpenData.App\bin\Debug\net8.0-windows\TainanOpenData.App.exe
```

第一次建置會自動還原 NuGet 套件，需要網路連線。

## 二、功能總覽

| 頁籤 | 功能 |
|---|---|
| ① AQI 空氣品質（ver2 原有功能） | 輸入 AQI Open Data 網址 → 即時讀取 → 左側顯示原始 JSON → 右側四種圖表（直條圖／折線圖／堆疊長條圖／散布圖）切換 → 勾選欄位即時更新圖表；API 失敗自動改用本機 `Data\data.json`，再失敗則可手動選檔 |
| ② 臺南開放資料 CSV × LiveCharts2（擴充） | 三筆資料集即時下載 → DataGrid 呈現 → X／Y／次要 Y 欄位自選 → 四種 LiveCharts2 圖表 → 關鍵字篩選 → 統計摘要 → 選取列／目前檢視／快速匯出 CSV |

三筆資料集：

| 代號 | 資料集 | 內容 |
|---|---|---|
| DS-01 | 臺南市醫療機構數（按鄉鎮市區） | 38 列 × 13 欄，合計 2,095 家 |
| DS-02 | 臺南市醫院病床數（按鄉鎮市區） | 38 列 × 13 欄，合計 6,962 床 |
| DS-03 | 臺南市醫事人員數（按人員類別） | 31 列 × 13 欄，合計 24,868 人 |

## 三、操作快速鍵

| 快速鍵 | 功能 |
|---|---|
| `Ctrl` + `1` / `2` / `3` | 切換到第二頁並立即下載第 1／2／3 筆資料集 |
| 篩選方塊按 `Enter` | 套用關鍵字篩選 |

## 四、資料夾結構

```
TainanOpenData_AQI.sln
src/TainanOpenData.App/
├── App.xaml(.cs)                 全域樣式與啟動
├── MainWindow.xaml(.cs)          主視窗、頁籤、時鐘、快速鍵
├── Views/
│   ├── AqiView.xaml(.cs)         ver2 AQI 功能（原樣移植）
│   └── TainanOpenDataView.xaml(.cs)  臺南 CSV + LiveCharts2 + 匯出
├── Models/
│   ├── AQIdata.cs                AQI 資料模型（ver2）
│   ├── DatasetDefinition.cs      三筆資料集定義
│   └── OpenDataTable.cs          CSV → DataTable 轉換
├── Services/
│   ├── AqiService.cs             AQI 讀取與備援
│   └── OpenDataCsvService.cs      下載／CSV 解析／匯出
└── Data/                         離線備援資料（data.json + 三筆 CSV 快取）
```

## 五、注意事項

- 環境部 AQI API 需有效 `api_key`；若回應為空，程式會自動改用 `Data\data.json`（46 筆測站），狀態列會標示資料來源。
- 台南三筆 CSV 為 UTF-8（含 BOM），程式已處理 BOM；若平台無法連線，會改用 `Data\` 內的快取檔。
- 匯出檔一律為 UTF-8（含 BOM），Excel 開啟中文不會亂碼。
- 「匯出選取列」使用系統存檔對話框；「快速匯出」不需對話框，直接寫入程式目錄下的 `Export\`。

完整功能說明、畫面截圖與程式碼請見 `docs\臺南開放資料_AQI整合分析平台_專題報告.docx`。
