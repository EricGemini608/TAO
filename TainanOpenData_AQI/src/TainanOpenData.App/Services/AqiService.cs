using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Threading.Tasks;
using TainanOpenData.App.Models;

namespace TainanOpenData.App.Services
{
    public sealed class AqiLoadResult
    {
        public List<AQIdata> Data { get; init; } = new();
        public string RawJson { get; init; } = string.Empty;
        public string Source { get; init; } = string.Empty;
    }

    /// <summary>
    /// 空氣品質（AQI）資料讀取服務，行為與 2026_WpfApp6 ver2 相同：
    /// 先打環境部 API，失敗或回傳非 JSON 陣列時改用本機 data.json。
    /// </summary>
    public sealed class AqiService
    {
        private static readonly HttpClient Http = new HttpClient
        {
            Timeout = TimeSpan.FromSeconds(12)
        };

        private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            WriteIndented = true,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        };

        public string ResolveFallbackPath()
        {
            string a = Path.Combine(AppContext.BaseDirectory, "Data", "data.json");
            if (File.Exists(a)) return a;

            string b = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "Data", "data.json"));
            if (File.Exists(b)) return b;

            return a;
        }

        public async Task<AqiLoadResult> LoadFromUrlAsync(string url)
        {
            string responseText = await Http.GetStringAsync(url);

            if (!responseText.TrimStart().StartsWith("["))
                throw new InvalidOperationException("API 回傳的不是 JSON 陣列（可能已達每日使用上限）。");

            var list = JsonSerializer.Deserialize<List<AQIdata>>(responseText, JsonOptions);
            if (list == null || list.Count == 0)
                throw new InvalidOperationException("API 回傳的資料筆數為 0。");

            return new AqiLoadResult
            {
                Data = list,
                RawJson = JsonSerializer.Serialize(list, JsonOptions),
                Source = "即時 API（環境部 aqx_p_432）"
            };
        }

        public Task<AqiLoadResult> LoadFromFileAsync(string path)
        {
            string json = File.ReadAllText(path);
            var list = JsonSerializer.Deserialize<List<AQIdata>>(json, JsonOptions) ?? new List<AQIdata>();

            return Task.FromResult(new AqiLoadResult
            {
                Data = list,
                RawJson = JsonSerializer.Serialize(list, JsonOptions),
                Source = $"本機檔案（{Path.GetFileName(path)}）"
            });
        }
    }
}
