using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using TainanOpenData.App.Models;

namespace TainanOpenData.App.Services
{
    public sealed class CsvLoadResult
    {
        public List<string> Headers { get; } = new();
        public List<string[]> Rows { get; } = new();
        public string Source { get; set; } = string.Empty;
        public string Url { get; set; } = string.Empty;
    }

    /// <summary>
    /// 負責「即時下載 → 解析 CSV →（必要時）改用本機快取 → 匯出 CSV」的服務。
    /// </summary>
    public sealed class OpenDataCsvService
    {
        private static readonly HttpClient Http = new HttpClient
        {
            Timeout = TimeSpan.FromSeconds(20)
        };

        /// <summary>
        /// 先從 data.tainan.gov.tw 即時下載；若網路失敗則自動改用 Data 資料夾內的離線快取。
        /// </summary>
        public async Task<CsvLoadResult> LoadAsync(DatasetDefinition definition)
        {
            string downloadError = string.Empty;

            try
            {
                byte[] bytes = await Http.GetByteArrayAsync(definition.Url);
                string text = Decode(bytes);

                var live = new CsvLoadResult
                {
                    Url = definition.Url,
                    Source = "即時下載（data.tainan.gov.tw）"
                };
                Parse(text, live);

                if (live.Rows.Count > 0)
                    return live;

                downloadError = "下載內容沒有資料列";
            }
            catch (Exception ex)
            {
                downloadError = ex.Message;
            }

            string localPath = definition.ResolveLocalPath();
            if (File.Exists(localPath))
            {
                var cached = new CsvLoadResult
                {
                    Url = definition.Url,
                    Source = $"本機快取（{Path.GetFileName(localPath)}）"
                };
                Parse(Decode(File.ReadAllBytes(localPath)), cached);
                if (cached.Rows.Count > 0)
                    return cached;
            }

            throw new InvalidOperationException(
                $"無法取得「{definition.Name}」。\n下載失敗原因：{downloadError}\n且找不到離線備援檔：{localPath}");
        }

        /// <summary>處理 BOM：台南開放資料平台的 CSV 為 UTF-8（含 BOM）。</summary>
        private static string Decode(byte[] bytes)
        {
            if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
                return Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3);

            return Encoding.UTF8.GetString(bytes);
        }

        /// <summary>支援雙引號包覆、欄位內逗號與換行的標準 CSV 解析。</summary>
        private static void Parse(string text, CsvLoadResult result)
        {
            result.Headers.Clear();
            result.Rows.Clear();

            var rows = new List<List<string>>();
            var current = new List<string>();
            var field = new StringBuilder();
            bool inQuotes = false;

            for (int i = 0; i < text.Length; i++)
            {
                char ch = text[i];

                if (inQuotes)
                {
                    if (ch == '"')
                    {
                        if (i + 1 < text.Length && text[i + 1] == '"')
                        {
                            field.Append('"');
                            i++;
                        }
                        else
                        {
                            inQuotes = false;
                        }
                    }
                    else
                    {
                        field.Append(ch);
                    }
                    continue;
                }

                switch (ch)
                {
                    case '"':
                        inQuotes = true;
                        break;
                    case ',':
                        current.Add(field.ToString());
                        field.Clear();
                        break;
                    case '\r':
                        break;
                    case '\n':
                        current.Add(field.ToString());
                        field.Clear();
                        rows.Add(current);
                        current = new List<string>();
                        break;
                    default:
                        field.Append(ch);
                        break;
                }
            }

            if (field.Length > 0 || current.Count > 0)
            {
                current.Add(field.ToString());
                rows.Add(current);
            }

            if (rows.Count == 0) return;

            result.Headers.AddRange(rows[0].Select(h => h.Trim()));

            foreach (var row in rows.Skip(1))
            {
                if (row.Count == 0) continue;
                if (row.All(string.IsNullOrWhiteSpace)) continue;
                result.Rows.Add(row.ToArray());
            }
        }

        /// <summary>
        /// 將指定資料列（例如使用者在 DataGrid 中勾選的列）另存為 CSV。
        /// 使用 UTF-8 with BOM，Excel 開啟中文不會亂碼。
        /// </summary>
        public void ExportRows(string filePath, OpenDataTable source, IEnumerable<DataRow> rows)
        {
            var sb = new StringBuilder();
            sb.AppendLine(string.Join(",", source.Headers.Select(Escape)));

            foreach (var row in rows)
            {
                sb.AppendLine(string.Join(",", source.Headers
                    .Select(h => Escape(OpenDataTable.FormatValue(row[source.ColumnNameOf(h)])))));
            }

            File.WriteAllText(filePath, sb.ToString(), new UTF8Encoding(true));
        }

        /// <summary>把目前圖表上呈現的 (類別, 數值) 資料另存為 CSV。</summary>
        public void ExportChartData(string filePath, string categoryHeader, string valueHeader,
            IReadOnlyList<string> labels, IReadOnlyList<double> values)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"{Escape(categoryHeader)},{Escape(valueHeader)}");

            for (int i = 0; i < labels.Count; i++)
                sb.AppendLine($"{Escape(labels[i])},{values[i].ToString(CultureInfo.InvariantCulture)}");

            File.WriteAllText(filePath, sb.ToString(), new UTF8Encoding(true));
        }

        private static string Escape(string value)
        {
            if (string.IsNullOrEmpty(value)) return string.Empty;
            bool needQuote = value.Contains(',') || value.Contains('"') || value.Contains('\n') || value.Contains('\r');
            string escaped = value.Replace("\"", "\"\"");
            return needQuote ? $"\"{escaped}\"" : escaped;
        }
    }
}
