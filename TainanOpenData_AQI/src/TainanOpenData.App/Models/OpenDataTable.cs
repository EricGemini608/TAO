using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using TainanOpenData.App.Services;

namespace TainanOpenData.App.Models
{
    /// <summary>
    /// 把解析後的 CSV 轉成 DataTable，方便 DataGrid 自動產生欄位、排序與篩選。
    /// DataTable 的欄位名稱統一用 c0、c1…（避免原始欄位含有 [] 等字元造成繫結問題），
    /// 原始中文欄位名則保存在 DataColumn.Caption 供畫面顯示與匯出使用。
    /// </summary>
    public sealed class OpenDataTable
    {
        public DatasetDefinition Definition { get; }
        public List<string> Headers { get; } = new();
        public List<string> NumericHeaders { get; } = new();
        public DataTable Table { get; } = new();
        public string Source { get; }

        private readonly Dictionary<string, string> _headerToColumn = new();
        private readonly Dictionary<string, string> _columnToHeader = new();

        private OpenDataTable(DatasetDefinition definition, string source)
        {
            Definition = definition;
            Source = source;
        }

        public static OpenDataTable Build(DatasetDefinition definition, CsvLoadResult result)
        {
            var table = new OpenDataTable(definition, result.Source);
            table.Headers.AddRange(result.Headers);

            // 1. 判斷每個欄位是否為數值欄位
            var numericFlags = new bool[table.Headers.Count];
            var numericCounts = new int[table.Headers.Count];

            for (int c = 0; c < table.Headers.Count; c++)
            {
                bool allNumeric = true;
                int count = 0;

                foreach (var row in result.Rows)
                {
                    string raw = c < row.Length ? row[c].Trim() : string.Empty;
                    if (raw.Length == 0) continue;
                    count++;
                    if (!double.TryParse(raw, NumberStyles.Any, CultureInfo.InvariantCulture, out _))
                    {
                        allNumeric = false;
                        break;
                    }
                }

                numericFlags[c] = allNumeric && count > 0;
                numericCounts[c] = count;
            }

            // 2. 建立 DataTable 欄位
            for (int c = 0; c < table.Headers.Count; c++)
            {
                string columnName = "c" + c.ToString(CultureInfo.InvariantCulture);
                var column = new DataColumn(columnName, numericFlags[c] ? typeof(double) : typeof(string))
                {
                    Caption = table.Headers[c]
                };
                table.Table.Columns.Add(column);
                table._headerToColumn[table.Headers[c]] = columnName;
                table._columnToHeader[columnName] = table.Headers[c];

                if (numericFlags[c]) table.NumericHeaders.Add(table.Headers[c]);
            }

            // 3. 填入資料
            foreach (var raw in result.Rows)
            {
                var dr = table.Table.NewRow();
                for (int c = 0; c < table.Headers.Count; c++)
                {
                    string value = c < raw.Length ? raw[c].Trim() : string.Empty;
                    if (numericFlags[c])
                    {
                        dr[c] = double.TryParse(value, NumberStyles.Any, CultureInfo.InvariantCulture, out double d)
                            ? d
                            : DBNull.Value;
                    }
                    else
                    {
                        dr[c] = value;
                    }
                }
                table.Table.Rows.Add(dr);
            }

            table.Table.AcceptChanges();
            return table;
        }

        public string ColumnNameOf(string header) =>
            _headerToColumn.TryGetValue(header, out var name) ? name : header;

        public string HeaderOf(string columnName) =>
            _columnToHeader.TryGetValue(columnName, out var header) ? header : columnName;

        public double ToDouble(object? value) =>
            value == null || value == DBNull.Value
                ? 0d
                : Convert.ToDouble(value, CultureInfo.InvariantCulture);

        public static string FormatValue(object? value)
        {
            if (value == null || value == DBNull.Value) return string.Empty;
            if (value is double d)
            {
                return Math.Abs(d - Math.Round(d)) < 1e-9
                    ? Math.Round(d).ToString("0", CultureInfo.InvariantCulture)
                    : d.ToString("0.##", CultureInfo.InvariantCulture);
            }
            return value.ToString() ?? string.Empty;
        }
    }
}
