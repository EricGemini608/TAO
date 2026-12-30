using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using LiveCharts;
using LiveCharts.Wpf;
using Microsoft.Win32;
using TainanOpenData.App.Models;
using TainanOpenData.App.Services;

namespace TainanOpenData.App.Views
{
    /// <summary>
    /// 2026_WpfApp6 ver2 的 AQI 空氣品質頁面，原樣移植為 UserControl：
    /// 網址輸入 → 即時讀取 → 原始 JSON 檢視 → 四種圖表類型 → 欄位勾選即時更新。
    /// </summary>
    public partial class AqiView : UserControl
    {
        private const string DefaultAqiUrl =
            "https://data.moenv.gov.tw/api/v2/aqx_p_432?api_key=e75b1660-e564-4107-aad5-a8be1f905dd9&limit=1000&sort=ImportDate desc&format=JSON";

        private readonly AqiService _service = new AqiService();

        private List<AQIdata> aqiDataList = new List<AQIdata>();

        private string selectedChartType = "Column";
        private string selectedChartTypeName = "直條圖 (Column)";

        /// <summary>可呈現於圖表的數值欄位（Key：AQIdata 屬性名，Value：中文標籤）。</summary>
        private readonly Dictionary<string, string> chartFields = new Dictionary<string, string>
        {
            { "aqi", "AQI" },
            { "pm25", "PM2.5" },
            { "pm10", "PM10" },
            { "o3", "O3" },
            { "o3_8hr", "O3 (8hr)" },
            { "co", "CO" },
            { "co_8hr", "CO (8hr)" },
            { "so2", "SO2" },
            { "so2_avg", "SO2 平均" },
            { "no2", "NO2" },
            { "nox", "NOx" },
            { "no", "NO" },
            { "pm25_avg", "PM2.5 平均" },
            { "pm10_avg", "PM10 平均" },
            { "wind_speed", "風速" },
            { "wind_direc", "風向" }
        };

        public AqiView()
        {
            InitializeComponent();
            UrlTextBox.Text = DefaultAqiUrl;
            InitializeFieldCheckBoxes();
        }

        private void InitializeFieldCheckBoxes()
        {
            FieldWrapPanel.Children.Clear();

            foreach (var field in chartFields)
            {
                var cb = new CheckBox
                {
                    Content = field.Value,
                    Tag = field.Key,
                    Margin = new Thickness(8, 3, 12, 3),
                    FontSize = 12.5,
                    FontWeight = FontWeights.Normal,
                    IsChecked = field.Key == "aqi" || field.Key == "pm25"
                };

                cb.Checked += FieldCheckBox_Changed;
                cb.Unchecked += FieldCheckBox_Changed;
                FieldWrapPanel.Children.Add(cb);
            }
        }

        private async void GetAqiButton_Click(object sender, RoutedEventArgs e)
        {
            string url = UrlTextBox.Text.Trim();
            GetAqiButton.IsEnabled = false;
            LoadingOverlay.Visibility = Visibility.Visible;
            StatusTextBlock.Text = "正在讀取 AQI 資料...";

            try
            {
                var result = await GetAqiAsync(url);
                aqiDataList = result.Data;

                ContentTextBox.Text = result.RawJson;
                UpdateChart();

                StatusTextBlock.Text =
                    $"[{result.Source}] 成功讀取 {aqiDataList.Count} 筆測站資料 | 圖表類型：{selectedChartTypeName} | 顯示欄位：{GetSelectedFieldNamesText()}";
            }
            catch (Exception ex)
            {
                ContentTextBox.Text = $"讀取發生未預期錯誤：\n{ex.Message}";
                StatusTextBlock.Text = $"讀取失敗：{ex.Message}";
            }
            finally
            {
                LoadingOverlay.Visibility = Visibility.Collapsed;
                GetAqiButton.IsEnabled = true;
            }
        }

        /// <summary>
        /// 先嘗試 API；失敗時改用 Data\data.json；再找不到才請使用者手動選檔（與 ver2 相同流程）。
        /// </summary>
        private async Task<AqiLoadResult> GetAqiAsync(string url)
        {
            if (!string.IsNullOrWhiteSpace(url))
            {
                try
                {
                    return await _service.LoadFromUrlAsync(url);
                }
                catch (Exception ex)
                {
                    StatusTextBlock.Text = $"API 串接失敗（{ex.Message}），改用本機 data.json...";
                }
            }

            string fallback = _service.ResolveFallbackPath();
            if (File.Exists(fallback))
                return await _service.LoadFromFileAsync(fallback);

            LoadingOverlay.Visibility = Visibility.Collapsed;

            var answer = MessageBox.Show(
                "API 無法連線，且在預設路徑找不到 data.json。\n\n是否手動選取您專案目錄下的 data.json 檔案？",
                "找不到預設檔案", MessageBoxButton.OKCancel, MessageBoxImage.Information);

            if (answer == MessageBoxResult.OK)
            {
                var dialog = new OpenFileDialog
                {
                    Title = "請選擇 data.json 檔案",
                    Filter = "JSON 檔案 (*.json)|*.json|所有檔案 (*.*)|*.*",
                    FileName = "data.json"
                };

                if (dialog.ShowDialog() == true)
                    return await _service.LoadFromFileAsync(dialog.FileName);
            }

            throw new FileNotFoundException("已取消選取本機 data.json 檔案。");
        }

        private void ChartTypeRadioButton_Checked(object sender, RoutedEventArgs e)
        {
            if (sender is RadioButton rb && rb.Tag is string chartType)
            {
                selectedChartType = chartType;
                selectedChartTypeName = rb.Content?.ToString() ?? chartType;

                if (StatusTextBlock == null) return;

                if (aqiDataList.Count > 0)
                {
                    UpdateChart();
                    StatusTextBlock.Text =
                        $"共 {aqiDataList.Count} 筆資料 | 圖表類型：{selectedChartTypeName} | 顯示欄位：{GetSelectedFieldNamesText()}";
                }
                else
                {
                    StatusTextBlock.Text = $"已切換圖表類型為：{selectedChartTypeName}（尚未載入資料）";
                }
            }
        }

        private void FieldCheckBox_Changed(object sender, RoutedEventArgs e)
        {
            if (aqiDataList.Count == 0)
            {
                if (StatusTextBlock != null)
                    StatusTextBlock.Text = $"已更新顯示欄位：{GetSelectedFieldNamesText()}（尚未載入資料）";
                return;
            }

            UpdateChart();
            StatusTextBlock.Text =
                $"共 {aqiDataList.Count} 筆資料 | 圖表類型：{selectedChartTypeName} | 顯示欄位：{GetSelectedFieldNamesText()}";
        }

        /// <summary>依勾選欄位與圖表類型動態更新 LiveCharts 圖表。</summary>
        private void UpdateChart()
        {
            if (aqiDataList.Count == 0)
            {
                AqiChart.Series = new SeriesCollection();
                return;
            }

            AqiChart.AxisX[0].Labels = aqiDataList.Select(d => d.sitename).ToList();

            var selected = FieldWrapPanel.Children
                .OfType<CheckBox>()
                .Where(cb => cb.IsChecked == true)
                .ToList();

            var seriesCollection = new SeriesCollection();

            foreach (var cb in selected)
            {
                string fieldKey = cb.Tag?.ToString() ?? string.Empty;
                string fieldTitle = cb.Content?.ToString() ?? fieldKey;

                var values = new ChartValues<double>(
                    aqiDataList.Select(item => item.GetNumericValue(fieldKey)));

                Series series = selectedChartType switch
                {
                    "Column" => new ColumnSeries { Title = fieldTitle, Values = values },
                    "StackedColumn" => new StackedColumnSeries { Title = fieldTitle, Values = values },
                    "Scatter" => new ScatterSeries { Title = fieldTitle, Values = values },
                    _ => new LineSeries
                    {
                        Title = fieldTitle,
                        Values = values,
                        PointGeometrySize = 6,
                        LineSmoothness = 0.2
                    }
                };

                seriesCollection.Add(series);
            }

            AqiChart.Series = seriesCollection;
        }

        private string GetSelectedFieldNamesText()
        {
            var names = FieldWrapPanel.Children
                .OfType<CheckBox>()
                .Where(cb => cb.IsChecked == true)
                .Select(cb => cb.Content?.ToString())
                .Where(name => !string.IsNullOrEmpty(name))
                .ToList();

            return names.Count > 0 ? string.Join("、", names) : "（無）";
        }
    }
}
