using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using LiveChartsCore;
using LiveChartsCore.Measure;
using LiveChartsCore.SkiaSharpView;
using LiveChartsCore.SkiaSharpView.Painting;
using Microsoft.Win32;
using SkiaSharp;
using TainanOpenData.App.Models;
using TainanOpenData.App.Services;

namespace TainanOpenData.App.Views
{
    /// <summary>
    /// 擴充頁面：即時讀取臺南市政府開放資料平台的三筆 CSV，
    /// 以 DataGrid 呈現、LiveCharts2 繪圖，並可將選取的資料列另存為 CSV。
    /// </summary>
    public partial class TainanOpenDataView : UserControl
    {
        private static readonly SKColor PrimaryColor = SKColor.Parse("#1E88E5");
        private static readonly SKColor SecondaryColor = SKColor.Parse("#26A69A");
        private static readonly SKColor GridLineColor = SKColor.Parse("#E8EEF5");

        private readonly OpenDataCsvService _service = new OpenDataCsvService();

        private DatasetDefinition? _definition;
        private OpenDataTable? _table;
        private DataTable? _viewTable;
        private string _keyword = string.Empty;
        private bool _suspend;

        private const string NoSecondary = "（不指定）";

        public TainanOpenDataView()
        {
            InitializeComponent();

            DatasetCombo.ItemsSource = DatasetDefinition.All;
            DatasetCombo.DisplayMemberPath = "Name";
            DatasetCombo.SelectedIndex = 0;
        }

        // ───────────────────────── 資料集切換與讀取 ─────────────────────────

        private void DatasetCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_suspend) return;
            if (DatasetCombo.SelectedItem is not DatasetDefinition def) return;

            _definition = def;
            DatasetNameText.Text = def.Name;
            DatasetDescText.Text = def.Description;
            DatasetMetaText.Text = $"資料來源：{def.Url}";
            StatusText.Text = $"已選擇「{def.Name}」，請按「即時讀取資料」。";
        }

        private async void LoadButton_Click(object sender, RoutedEventArgs e)
        {
            await LoadDatasetAsync();
        }

        /// <summary>
        /// 供快速鍵（Ctrl+1／2／3）呼叫：切換資料集並立刻下載。
        /// </summary>
        public Task QuickLoadAsync(int index)
        {
            if (index < 0 || index >= DatasetDefinition.All.Count) return Task.CompletedTask;
            DatasetCombo.SelectedIndex = index;
            return LoadDatasetAsync();
        }

        private async Task LoadDatasetAsync()
        {
            if (DatasetCombo.SelectedItem is not DatasetDefinition def) return;

            LoadButton.IsEnabled = false;
            BusyText.Text = $"正在下載「{def.Name}」…";
            BusyOverlay.Visibility = Visibility.Visible;
            StatusText.Text = "正在連線 data.tainan.gov.tw 即時下載 CSV…";

            try
            {
                CsvLoadResult result = await _service.LoadAsync(def);
                _table = OpenDataTable.Build(def, result);

                PopulateColumnSelectors();
                _keyword = string.Empty;
                FilterBox.Text = string.Empty;
                ApplyFilterAndRefresh();

                string numericInfo = string.Join("、", _table.NumericHeaders.Take(6));
                StatusText.Text =
                    $"[{result.Source}] {def.Name}：共 {_table.Table.Rows.Count} 筆資料、{_table.Headers.Count} 個欄位" +
                    $"（數值欄位：{numericInfo}{( _table.NumericHeaders.Count > 6 ? "…" : string.Empty )}）";
                DatasetMetaText.Text =
                    $"筆數：{_table.Table.Rows.Count}　欄位：{_table.Headers.Count}\n來源：{result.Source}";
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "讀取失敗", MessageBoxButton.OK, MessageBoxImage.Error);
                StatusText.Text = "讀取失敗：" + ex.Message.Split('\n')[0];
            }
            finally
            {
                BusyOverlay.Visibility = Visibility.Collapsed;
                LoadButton.IsEnabled = true;
            }
        }

        private void PopulateColumnSelectors()
        {
            if (_table == null) return;

            _suspend = true;

            XCombo.ItemsSource = _table.Headers.ToList();
            XCombo.SelectedItem = _table.Headers.FirstOrDefault();

            YCombo.ItemsSource = _table.NumericHeaders.ToList();

            // 預設挑「合計」欄位，沒有就挑總和最大的數值欄位
            string? preferred = _table.NumericHeaders
                .FirstOrDefault(h => h == "總計")
                ?? _table.NumericHeaders
                    .OrderByDescending(h => _table.Table.AsEnumerable()
                        .Sum(r => _table.ToDouble(r[_table.ColumnNameOf(h)])))
                    .FirstOrDefault();

            YCombo.SelectedItem = preferred;

            var secondary = new List<string> { NoSecondary };
            secondary.AddRange(_table.NumericHeaders);
            Y2Combo.ItemsSource = secondary;
            Y2Combo.SelectedItem = NoSecondary;

            ChartTypeCombo.SelectedIndex = 0;

            _suspend = false;
        }

        // ───────────────────────── 篩選 ─────────────────────────

        private void FilterBox_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
        {
            if (e.Key == System.Windows.Input.Key.Enter) FilterButton_Click(sender, e);
        }

        private void FilterButton_Click(object sender, RoutedEventArgs e)
        {
            if (_table == null)
            {
                MessageBox.Show("請先按「即時讀取資料」載入資料。", "尚未載入資料",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            _keyword = FilterBox.Text.Trim();
            ApplyFilterAndRefresh();
            StatusText.Text = _keyword.Length == 0
                ? "已清除篩選，顯示全部資料。"
                : $"已套用篩選「{_keyword}」：符合 {_viewTable?.Rows.Count ?? 0} / {_table.Table.Rows.Count} 筆。";
        }

        private void ClearFilterButton_Click(object sender, RoutedEventArgs e)
        {
            FilterBox.Text = string.Empty;
            if (_table == null) return;

            _keyword = string.Empty;
            ApplyFilterAndRefresh();
            StatusText.Text = "已清除篩選，顯示全部資料。";
        }

        private void ApplyFilterAndRefresh()
        {
            if (_table == null) return;

            if (_keyword.Length == 0)
            {
                _viewTable = _table.Table;
            }
            else
            {
                var filtered = _table.Table.Clone();
                foreach (DataRow row in _table.Table.Rows)
                {
                    bool hit = row.ItemArray.Any(v =>
                        v != null && v != DBNull.Value &&
                        Convert.ToString(v, CultureInfo.InvariantCulture)!
                            .Contains(_keyword, StringComparison.OrdinalIgnoreCase));

                    if (hit) filtered.ImportRow(row);
                }
                filtered.AcceptChanges();
                _viewTable = filtered;
            }

            DataGrid1.ItemsSource = _viewTable.DefaultView;
            UpdateStats();
            UpdateChart();
        }

        // ───────────────────────── DataGrid ─────────────────────────

        private void DataGrid1_AutoGeneratingColumn(object sender, DataGridAutoGeneratingColumnEventArgs e)
        {
            if (_table == null) return;

            string header = _table.HeaderOf(e.PropertyName);
            e.Column.Header = header;
            e.Column.MinWidth = 70;
            e.Column.Width = DataGridLength.Auto;

            bool numeric = _table.NumericHeaders.Contains(header);

            if (e.Column is DataGridTextColumn textColumn && numeric)
            {
                var style = new Style(typeof(TextBlock));
                style.Setters.Add(new Setter(TextBlock.TextAlignmentProperty, TextAlignment.Right));
                style.Setters.Add(new Setter(TextBlock.PaddingProperty, new Thickness(0, 0, 8, 0)));
                textColumn.ElementStyle = style;
            }
        }

        private void DataGrid1_LoadingRow(object sender, DataGridRowEventArgs e)
        {
            e.Row.Header = (e.Row.GetIndex() + 1).ToString(CultureInfo.InvariantCulture);
        }

        private void DataGrid1_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            int count = DataGrid1.SelectedItems.Count;
            SelectionText.Text = count == 0 ? "尚未選取資料列" : $"已選取 {count} 列";
        }

        // ───────────────────────── 統計 ─────────────────────────

        /// <summary>
        /// 取出目前檢視的資料列，並排除 CSV 最下方的「總計／合計」彙總列，
        /// 避免圖表被單一彙總值壓扁。
        /// </summary>
        private List<DataRow> DataRowsForChart()
        {
            if (_table == null || _viewTable == null) return new List<DataRow>();

            string firstColumn = _table.ColumnNameOf(_table.Headers[0]);

            return _viewTable.Rows.Cast<DataRow>()
                .Where(r =>
                {
                    string value = (Convert.ToString(r[firstColumn]) ?? string.Empty).Trim();
                    return value != "總計" && value != "合計";
                })
                .ToList();
        }

        private void UpdateStats()
        {
            if (_table == null || _viewTable == null)
            {
                StatsText.Text = "－";
                return;
            }

            string yHeader = YCombo.SelectedItem as string ?? string.Empty;
            var rows = DataRowsForChart();

            if (yHeader.Length == 0 || rows.Count == 0)
            {
                StatsText.Text = $"資料列：{rows.Count}";
                return;
            }

            string yColumn = _table.ColumnNameOf(yHeader);
            var values = rows.Select(r => _table.ToDouble(r[yColumn])).ToList();

            var sb = new StringBuilder();
            sb.AppendLine($"資料列數：{rows.Count} 筆（已排除總計列）");
            sb.AppendLine($"欄位：{yHeader}（{_table.Definition.Unit}）");
            sb.AppendLine($"合計 {values.Sum():N0}　平均 {values.Average():N1}");
            sb.AppendLine($"最大 {values.Max():N0}　最小 {values.Min():N0}");
            sb.Append("最高：");

            var top = rows.OrderByDescending(r => _table.ToDouble(r[yColumn])).FirstOrDefault();
            if (top != null)
                sb.Append($"{Convert.ToString(top[_table.ColumnNameOf(_table.Headers[0])])}（{_table.ToDouble(top[yColumn]):N0}）");

            StatsText.Text = sb.ToString();
        }

        // ───────────────────────── 圖表 ─────────────────────────

        private void ChartSetting_Changed(object sender, RoutedEventArgs e)
        {
            if (_suspend || _table == null) return;
            UpdateChart();
            UpdateStats();
        }

        private void UpdateChart()
        {
            if (_table == null || _viewTable == null)
            {
                ChartHint.Visibility = Visibility.Visible;
                TainanChart.Visibility = Visibility.Collapsed;
                TainanPieChart.Visibility = Visibility.Collapsed;
                TainanChart.Series = Array.Empty<ISeries>();
                TainanPieChart.Series = Array.Empty<ISeries>();
                return;
            }

            string? xHeader = XCombo.SelectedItem as string;
            string? yHeader = YCombo.SelectedItem as string;
            if (string.IsNullOrEmpty(xHeader) || string.IsNullOrEmpty(yHeader))
            {
                ChartHint.Text = "請選擇 X 軸與 Y 軸欄位";
                ChartHint.Visibility = Visibility.Visible;
                return;
            }

            string xColumn = _table.ColumnNameOf(xHeader);
            string yColumn = _table.ColumnNameOf(yHeader);

            IEnumerable<DataRow> rows = DataRowsForChart();

            if (ExcludeZeroCheck.IsChecked == true)
                rows = rows.Where(r => Math.Abs(_table.ToDouble(r[yColumn])) > 1e-9);

            if (TopNCheck.IsChecked == true)
                rows = rows.OrderByDescending(r => _table.ToDouble(r[yColumn])).Take(15);

            var list = rows.ToList();

            if (list.Count == 0)
            {
                ChartHint.Text = "目前沒有可繪製的資料（可取消「排除 0 值」再試）";
                ChartHint.Visibility = Visibility.Visible;
                TainanChart.Series = Array.Empty<ISeries>();
                TainanPieChart.Series = Array.Empty<ISeries>();
                return;
            }

            var labels = list.Select(r => Convert.ToString(r[xColumn]) ?? string.Empty).ToArray();
            var values = list.Select(r => _table.ToDouble(r[yColumn])).ToArray();

            int chartType = ChartTypeCombo.SelectedIndex;

            if (chartType == 3)
            {
                BuildPie(labels, values, yHeader);
            }
            else
            {
                BuildCartesian(labels, values, xHeader, yHeader, chartType);
            }

            ChartHint.Visibility = Visibility.Collapsed;
        }

        private void BuildCartesian(string[] labels, double[] values, string xHeader, string yHeader, int chartType)
        {
            TainanPieChart.Visibility = Visibility.Collapsed;
            TainanChart.Visibility = Visibility.Visible;

            var series = new List<ISeries>();

            if (chartType == 0)
            {
                series.Add(new ColumnSeries<double>
                {
                    Name = yHeader,
                    Values = values,
                    Fill = new SolidColorPaint(PrimaryColor),
                    MaxBarWidth = 30
                });
            }
            else if (chartType == 1)
            {
                series.Add(new LineSeries<double>
                {
                    Name = yHeader,
                    Values = values,
                    Stroke = new SolidColorPaint(PrimaryColor) { StrokeThickness = 3 },
                    GeometrySize = 9,
                    GeometryStroke = new SolidColorPaint(PrimaryColor) { StrokeThickness = 2 },
                    GeometryFill = new SolidColorPaint(SKColors.White),
                    LineSmoothness = 0.15,
                    Fill = null
                });
            }
            else
            {
                series.Add(new StackedColumnSeries<double>
                {
                    Name = yHeader,
                    Values = values,
                    Fill = new SolidColorPaint(PrimaryColor),
                    MaxBarWidth = 30
                });
            }

            // 次要數值欄位（可選）
            if (Y2Combo.SelectedItem is string second && second != NoSecondary && second != yHeader
                && _table != null)
            {
                string secondColumn = _table.ColumnNameOf(second);
                string xColumnName = _table.ColumnNameOf(xHeader);

                var map = new Dictionary<string, double>();
                foreach (DataRow row in _viewTable!.Rows)
                {
                    string key = Convert.ToString(row[xColumnName]) ?? string.Empty;
                    if (!map.ContainsKey(key))
                        map[key] = _table.ToDouble(row[secondColumn]);
                }

                var aligned = labels.Select(l => map.TryGetValue(l, out double v) ? v : 0d).ToArray();

                if (chartType == 1)
                {
                    series.Add(new LineSeries<double>
                    {
                        Name = second,
                        Values = aligned,
                        Stroke = new SolidColorPaint(SecondaryColor) { StrokeThickness = 3 },
                        GeometrySize = 8,
                        LineSmoothness = 0.15,
                        Fill = null
                    });
                }
                else
                {
                    series.Add(new ColumnSeries<double>
                    {
                        Name = second,
                        Values = aligned,
                        Fill = new SolidColorPaint(SecondaryColor),
                        MaxBarWidth = 22
                    });
                }
            }

            TainanChart.Series = series.ToArray();

            TainanChart.XAxes = new Axis[]
            {
                new Axis
                {
                    Name = xHeader,
                    Labels = labels,
                    LabelsRotation = -42,
                    TextSize = 11,
                    NameTextSize = 12,
                    SeparatorsPaint = new SolidColorPaint(GridLineColor) { StrokeThickness = 1 }
                }
            };

            TainanChart.YAxes = new Axis[]
            {
                new Axis
                {
                    Name = $"{yHeader}（{_table?.Definition.Unit}）",
                    NameTextSize = 12,
                    TextSize = 11,
                    MinLimit = 0,
                    SeparatorsPaint = new SolidColorPaint(GridLineColor) { StrokeThickness = 1 }
                }
            };
        }

        private void BuildPie(string[] labels, double[] values, string yHeader)
        {
            TainanChart.Visibility = Visibility.Collapsed;
            TainanPieChart.Visibility = Visibility.Visible;

            var total = values.Sum();
            var slices = new List<ISeries>();

            for (int i = 0; i < labels.Length; i++)
            {
                if (values[i] <= 0) continue;

                slices.Add(new PieSeries<double>
                {
                    Name = labels[i],
                    Values = new[] { values[i] },
                    DataLabelsPaint = new SolidColorPaint(SKColors.White),
                    DataLabelsSize = 11,
                    DataLabelsPosition = PolarLabelsPosition.Middle,
                    DataLabelsFormatter = point =>
                        total > 0 ? (point.Coordinate.PrimaryValue / total * 100).ToString("0.0") + "%" : string.Empty
                });
            }

            TainanPieChart.Series = slices.ToArray();
        }

        // ───────────────────────── 匯出 ─────────────────────────

        private void ExportSelectedButton_Click(object sender, RoutedEventArgs e)
        {
            if (_table == null)
            {
                MessageBox.Show("請先載入資料。", "尚未載入資料", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var rows = DataGrid1.SelectedItems
                .OfType<DataRowView>()
                .Select(v => v.Row)
                .ToList();

            if (rows.Count == 0)
            {
                MessageBox.Show("請先在表格中選取至少一列資料（可按住 Ctrl 或 Shift 多選）。",
                    "尚未選取資料列", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var dialog = new SaveFileDialog
            {
                Title = "儲存選取的資料列",
                Filter = "CSV 檔案 (*.csv)|*.csv",
                FileName = $"{_definition?.Key}_{DateTime.Now:yyyyMMdd_HHmm}_選取{rows.Count}列.csv"
            };

            if (dialog.ShowDialog() != true) return;

            try
            {
                _service.ExportRows(dialog.FileName, _table, rows);
                StatusText.Text = $"已將選取的 {rows.Count} 筆資料存檔：{dialog.FileName}";
                MessageBox.Show($"已儲存 {rows.Count} 筆選取資料。\n\n{dialog.FileName}\n\n檔案為 UTF-8（含 BOM），可直接用 Excel 開啟。",
                    "存檔完成", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("存檔失敗：" + ex.Message, "錯誤", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void QuickExportButton_Click(object sender, RoutedEventArgs e)
        {
            if (_table == null || _viewTable == null)
            {
                MessageBox.Show("請先載入資料。", "尚未載入資料", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var selected = DataGrid1.SelectedItems.OfType<DataRowView>().Select(v => v.Row).ToList();
            bool hasSelection = selected.Count > 0;
            var rows = hasSelection ? selected : _viewTable.Rows.Cast<DataRow>().ToList();

            try
            {
                string folder = System.IO.Path.Combine(AppContext.BaseDirectory, "Export");
                System.IO.Directory.CreateDirectory(folder);

                string fileName = $"{_definition?.Key}_{DateTime.Now:yyyyMMdd_HHmmss}" +
                                  $"_{(hasSelection ? "選取" : "全部")}{rows.Count}列.csv";
                string path = System.IO.Path.Combine(folder, fileName);

                _service.ExportRows(path, _table, rows);

                StatusText.Text = $"快速匯出完成：{path}";
                MessageBox.Show($"已將 {(hasSelection ? "選取的" : "目前檢視的")} {rows.Count} 筆資料存檔。\n\n{path}",
                    "快速匯出完成", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("匯出失敗：" + ex.Message, "錯誤", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void ExportViewButton_Click(object sender, RoutedEventArgs e)
        {
            if (_table == null || _viewTable == null)
            {
                MessageBox.Show("請先載入資料。", "尚未載入資料", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var rows = _viewTable.Rows.Cast<DataRow>().ToList();

            var dialog = new SaveFileDialog
            {
                Title = "匯出目前檢視的資料",
                Filter = "CSV 檔案 (*.csv)|*.csv",
                FileName = $"{_definition?.Key}_{DateTime.Now:yyyyMMdd_HHmm}_全部{rows.Count}列.csv"
            };

            if (dialog.ShowDialog() != true) return;

            try
            {
                _service.ExportRows(dialog.FileName, _table, rows);
                StatusText.Text = $"已匯出目前檢視的 {rows.Count} 筆資料：{dialog.FileName}";
            }
            catch (Exception ex)
            {
                MessageBox.Show("匯出失敗：" + ex.Message, "錯誤", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }
}
