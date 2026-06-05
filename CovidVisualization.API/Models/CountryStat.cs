namespace CovidVisualization.API.Models;

public class CountryStat
{
    public int Id { get; set; }
    public string CountryName { get; set; } = string.Empty;
    public string? Iso3 { get; set; }
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public long Confirmed { get; set; }
    public long Deaths { get; set; }
    public long Recovered { get; set; }
    public long Active { get; set; }
    public long DailyConfirmed { get; set; }
    public long DailyDeaths { get; set; }
    public long DailyRecovered { get; set; }
    public long DailyActive { get; set; }
    public DateTime StatDate { get; set; }
}
