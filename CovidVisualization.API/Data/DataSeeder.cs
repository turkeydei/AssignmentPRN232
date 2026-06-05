using System.Globalization;
using CovidVisualization.API.Models;
using CsvHelper;
using CsvHelper.Configuration;

namespace CovidVisualization.API.Data;

public static class DataSeeder
{
    public static async Task SeedAsync(CovidDbContext context, IWebHostEnvironment env)
    {
        if (context.CountryStats.Any())
            return;

        // Resolve data path
        var dataPath = Path.Combine(env.ContentRootPath, "..", "Data");
        if (!Directory.Exists(dataPath))
            dataPath = Path.Combine(env.ContentRootPath, "Data");

        // ── 1. Read time-series files (for Lat/Lon + previous-day values) ─────
        var confirmedTs  = ReadTimeSeries(Path.Combine(dataPath, "time_series_covid19_confirmed_global.csv"));
        var deathsTs     = ReadTimeSeries(Path.Combine(dataPath, "time_series_covid19_deaths_global.csv"));
        var recoveredTs  = ReadTimeSeries(Path.Combine(dataPath, "time_series_covid19_recovered_global.csv"));

        // ── 2. Read daily_report snapshot (02-21-2022.csv) ────────────────────
        //       Group rows by Country_Region, summing numeric fields
        var dailyReportPath = Directory.GetFiles(dataPath, "*.csv")
            .FirstOrDefault(f => !f.Contains("time_series"));

        var dailySnapshot = dailyReportPath != null
            ? ReadDailyReport(dailyReportPath)
            : new Dictionary<string, DailyReportRow>(StringComparer.OrdinalIgnoreCase);

        // Report date (used as StatDate)
        var reportDate = dailySnapshot.Values.FirstOrDefault()?.ReportDate ?? DateTime.UtcNow.Date;

        // Previous day in time-series (day before the report date)
        var prevDate = reportDate.AddDays(-1);

        // ── 3. Union all known country names ──────────────────────────────────
        var countries = confirmedTs.Keys
            .Union(deathsTs.Keys)
            .Union(recoveredTs.Keys)
            .Union(dailySnapshot.Keys)
            .Where(c => !string.IsNullOrWhiteSpace(c))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        // ── 4. Build CountryStat records ──────────────────────────────────────
        var stats = new List<CountryStat>();
        var id = 1;

        foreach (var country in countries)
        {
            confirmedTs.TryGetValue(country,  out var cTs);
            deathsTs.TryGetValue(country,     out var dTs);
            recoveredTs.TryGetValue(country,  out var rTs);
            dailySnapshot.TryGetValue(country, out var snap);

            // Current-day totals: prefer daily_report snapshot, fall back to time-series
            long confirmedVal  = snap?.Confirmed ?? GetTsValue(cTs, reportDate);
            long deathsVal     = snap?.Deaths    ?? GetTsValue(dTs, reportDate);

            // Recovered: JHU ngừng cập nhật từ 8/2021 → dùng ngày cuối có dữ liệu thực
            long recoveredVal  = snap?.Recovered > 0
                                    ? snap!.Recovered
                                    : GetLastNonZeroValue(rTs);   // ← lấy giá trị cuối cùng != 0

            long activeVal     = snap?.Active > 0
                                    ? snap!.Active
                                    : Math.Max(0, confirmedVal - deathsVal - recoveredVal);

            // Previous-day totals from time-series
            long prevConfirmed = GetTsValue(cTs, prevDate);
            long prevDeaths    = GetTsValue(dTs, prevDate);
            long prevRecovered = GetTsValue(rTs, prevDate);
            long prevActive    = Math.Max(0, prevConfirmed - prevDeaths - prevRecovered);

            // DailyIncrease = today (from daily_report) − yesterday (from time-series)
            long dailyConfirmed  = Math.Max(0, confirmedVal  - prevConfirmed);
            long dailyDeaths     = Math.Max(0, deathsVal     - prevDeaths);
            long dailyRecovered  = Math.Max(0, recoveredVal  - prevRecovered);
            long dailyActive     = activeVal - prevActive;

            // Geo: prefer time-series lat/lon
            double lat = cTs?.Latitude ?? dTs?.Latitude ?? rTs?.Latitude ?? 0;
            double lon = cTs?.Longitude ?? dTs?.Longitude ?? rTs?.Longitude ?? 0;

            stats.Add(new CountryStat
            {
                Id             = id++,
                CountryName    = country,
                Iso3           = snap?.Iso3 ?? CountryIsoMapper.GetIso3(country),
                Latitude       = lat,
                Longitude      = lon,
                Confirmed      = confirmedVal,
                Deaths         = deathsVal,
                Recovered      = recoveredVal,
                Active         = activeVal,
                DailyConfirmed = dailyConfirmed,
                DailyDeaths    = dailyDeaths,
                DailyRecovered = dailyRecovered,
                DailyActive    = dailyActive,
                StatDate       = reportDate
            });
        }

        context.CountryStats.AddRange(stats.OrderByDescending(s => s.Confirmed));
        await context.SaveChangesAsync();
    }

    // ── Helpers ──────────────────────────────────────────────────────────────

    /// <summary>Lấy giá trị tại ngày cụ thể, hoặc ngày gần nhất trước đó.</summary>
    private static long GetTsValue(CountryTimeSeries? ts, DateTime date)
    {
        if (ts == null) return 0;
        // Try exact date first, then nearest available date
        if (ts.DailyValues.TryGetValue(date, out var v)) return v;
        var nearest = ts.DailyValues.Keys
            .Where(d => d <= date)
            .OrderByDescending(d => d)
            .FirstOrDefault();
        return nearest != default && ts.DailyValues.TryGetValue(nearest, out var vn) ? vn : 0;
    }

    /// <summary>
    /// Lấy giá trị lớn nhất theo thời gian (ngày cuối cùng có dữ liệu != 0).
    /// Dùng cho Recovered vì JHU ngừng cập nhật từ tháng 8/2021.
    /// </summary>
    private static long GetLastNonZeroValue(CountryTimeSeries? ts)
    {
        if (ts == null) return 0;
        var lastDate = ts.DailyValues
            .Where(kv => kv.Value > 0)
            .OrderByDescending(kv => kv.Key)
            .Select(kv => (DateTime?)kv.Key)
            .FirstOrDefault();
        return lastDate.HasValue && ts.DailyValues.TryGetValue(lastDate.Value, out var v) ? v : 0;
    }

    // ── Read time-series CSV ──────────────────────────────────────────────────
    private static Dictionary<string, CountryTimeSeries> ReadTimeSeries(string filePath)
    {
        var result = new Dictionary<string, CountryTimeSeries>(StringComparer.OrdinalIgnoreCase);
        if (!File.Exists(filePath)) return result;

        using var reader = new StreamReader(filePath);
        using var csv    = new CsvReader(reader, new CsvConfiguration(CultureInfo.InvariantCulture)
        {
            BadDataFound    = null,
            MissingFieldFound = null
        });

        csv.Read();
        csv.ReadHeader();
        var headers     = csv.HeaderRecord ?? Array.Empty<string>();
        var dateColumns = headers.Skip(4).ToList();

        while (csv.Read())
        {
            var country = csv.GetField("Country/Region")?.Trim() ?? "";
            if (string.IsNullOrEmpty(country)) continue;

            var lat = double.TryParse(csv.GetField("Lat"),  NumberStyles.Any, CultureInfo.InvariantCulture, out var la) ? la : 0;
            var lon = double.TryParse(csv.GetField("Long"), NumberStyles.Any, CultureInfo.InvariantCulture, out var lo) ? lo : 0;

            if (!result.TryGetValue(country, out var series))
            {
                series = new CountryTimeSeries { Latitude = lat, Longitude = lon };
                result[country] = series;
            }

            foreach (var col in dateColumns)
            {
                if (!DateTime.TryParseExact(col, "M/d/yy", CultureInfo.InvariantCulture,
                        DateTimeStyles.None, out var date)) continue;

                var raw = csv.GetField(col);
                if (!long.TryParse(raw, NumberStyles.Any, CultureInfo.InvariantCulture, out var value))
                    value = 0;

                if (series.DailyValues.TryGetValue(date, out var existing))
                    series.DailyValues[date] = existing + value;
                else
                    series.DailyValues[date] = value;
            }
        }

        return result;
    }

    // ── Read daily_report CSV ─────────────────────────────────────────────────
    private static Dictionary<string, DailyReportRow> ReadDailyReport(string filePath)
    {
        // Accumulator: group Province_State rows → one row per Country_Region
        var accum = new Dictionary<string, DailyReportRow>(StringComparer.OrdinalIgnoreCase);

        using var reader = new StreamReader(filePath);
        using var csv    = new CsvReader(reader, new CsvConfiguration(CultureInfo.InvariantCulture)
        {
            BadDataFound      = null,
            MissingFieldFound = null,
            HeaderValidated   = null
        });

        csv.Read();
        csv.ReadHeader();

        while (csv.Read())
        {
            var country = csv.GetField("Country_Region")?.Trim() ?? "";
            if (string.IsNullOrEmpty(country)) continue;

            long confirmed  = ParseLong(csv.GetField("Confirmed"));
            long deaths     = ParseLong(csv.GetField("Deaths"));
            long recovered  = ParseLong(csv.GetField("Recovered"));
            long active     = ParseLong(csv.GetField("Active"));
            var  iso3       = csv.GetField("ISO3")?.Trim() ?? "";
            var  dateStr    = csv.GetField("Date")?.Trim() ?? "";

            DateTime.TryParse(dateStr, CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var reportDate);

            if (!accum.TryGetValue(country, out var row))
            {
                row = new DailyReportRow { Country = country, Iso3 = iso3, ReportDate = reportDate };
                accum[country] = row;
            }

            row.Confirmed  += confirmed;
            row.Deaths     += deaths;
            row.Recovered  += recovered;
            row.Active     += active;

            // Keep first valid ISO3 found
            if (string.IsNullOrEmpty(row.Iso3) && !string.IsNullOrEmpty(iso3))
                row.Iso3 = iso3;

            if (row.ReportDate == default && reportDate != default)
                row.ReportDate = reportDate;
        }

        return accum;
    }

    private static long ParseLong(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return 0;
        return long.TryParse(s.Split('.')[0], NumberStyles.Any,
            CultureInfo.InvariantCulture, out var v) ? v : 0;
    }

    // ── Inner types ───────────────────────────────────────────────────────────

    private class CountryTimeSeries
    {
        public double Latitude  { get; set; }
        public double Longitude { get; set; }
        public Dictionary<DateTime, long> DailyValues { get; } = new();
    }

    private class DailyReportRow
    {
        public string   Country    { get; set; } = "";
        public string   Iso3       { get; set; } = "";
        public DateTime ReportDate { get; set; }
        public long     Confirmed  { get; set; }
        public long     Deaths     { get; set; }
        public long     Recovered  { get; set; }
        public long     Active     { get; set; }
    }
}
