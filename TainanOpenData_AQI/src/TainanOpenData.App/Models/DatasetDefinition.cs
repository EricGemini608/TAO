using System.Collections.Generic;
using System.IO;

namespace TainanOpenData.App.Models
{
    /// <summary>
    /// 一筆資料集的定義：名稱、下載網址、離線備援檔名、說明與單位。
    /// </summary>
    public sealed class DatasetDefinition
    {
        public required string Key { get; init; }
        public required string Name { get; init; }
        public required string Url { get; init; }
        public required string LocalFileName { get; init; }
        public required string Description { get; init; }
        public string Unit { get; init; } = string.Empty;
        public string CategoryName { get; init; } = "項目";

        /// <summary>離線備援檔案的完整路徑（Data 資料夾）。</summary>
        public string ResolveLocalPath()
        {
            string a = Path.Combine(System.AppContext.BaseDirectory, "Data", LocalFileName);
            if (File.Exists(a)) return a;

            // 從 Visual Studio 直接執行時，輸出目錄可能還沒有複製到 Data 資料夾，退回專案原始資料夾
            string b = Path.Combine(System.AppContext.BaseDirectory, "..", "..", "..", "Data", LocalFileName);
            return Path.GetFullPath(b);
        }

        public static IReadOnlyList<DatasetDefinition> All { get; } = new List<DatasetDefinition>
        {
            new DatasetDefinition
            {
                Key = "DS-01",
                Name = "① 臺南市醫療機構數（按鄉鎮市區）",
                Url = "https://data.tainan.gov.tw/File/ResourceCsvDownload/6c16b2c8-92b6-49d9-98b5-02966462172c",
                LocalFileName = "tainan_medical_institutions.csv",
                Description = "臺南市各鄉鎮市區的醫療機構家數，依市立（含委託經營）、其他公立、非公立，以及醫院／診所分類統計。",
                Unit = "家",
                CategoryName = "鄉鎮市區"
            },
            new DatasetDefinition
            {
                Key = "DS-02",
                Name = "② 臺南市醫院病床數（按鄉鎮市區）",
                Url = "https://data.tainan.gov.tw/File/ResourceCsvDownload/b1239787-7755-4eb5-8d3c-26cec151fd30",
                LocalFileName = "tainan_hospital_beds.csv",
                Description = "臺南市各鄉鎮市區醫院（含市立委託經營、其他公立、非公立）的病床總數分布。",
                Unit = "床",
                CategoryName = "鄉鎮市區"
            },
            new DatasetDefinition
            {
                Key = "DS-03",
                Name = "③ 臺南市醫事人員數（按人員類別）",
                Url = "https://data.tainan.gov.tw/File/ResourceCsvDownload/3a79b285-139a-498a-8700-b3555eb00025",
                LocalFileName = "tainan_medical_staff.csv",
                Description = "臺南市各類醫事人員（醫師、中醫師、牙醫師、藥師、護理師…）人數，含醫院與診所分項。",
                Unit = "人",
                CategoryName = "醫事人員"
            }
        };
    }
}
