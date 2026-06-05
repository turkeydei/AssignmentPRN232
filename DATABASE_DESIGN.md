# Database Design - COVID-19 Visualization

## ERD

```
┌─────────────────────────────────────┐
│           CountryStat               │
├─────────────────────────────────────┤
│ PK  Id              INT             │
│     CountryName     NVARCHAR(200)   │ UNIQUE
│     Iso3            CHAR(3)         │  -- ISO 3166-1 alpha-3 (cho bản đồ)
│     Latitude        FLOAT           │
│     Longitude       FLOAT           │
│     Confirmed       BIGINT          │
│     Deaths          BIGINT          │
│     Recovered       BIGINT          │
│     Active          BIGINT          │  -- Confirmed - Deaths - Recovered
│     DailyConfirmed  BIGINT          │
│     DailyDeaths     BIGINT          │
│     DailyRecovered  BIGINT          │
│     DailyActive     BIGINT          │
│     StatDate        DATETIME        │
└─────────────────────────────────────┘
```

## Nguồn dữ liệu

| File CSV | Mục đích |
|----------|----------|
| `time_series_covid19_confirmed_global.csv` | Tổng ca nhiễm theo ngày |
| `time_series_covid19_deaths_global.csv` | Tổng ca tử vong theo ngày |
| `time_series_covid19_recovered_global.csv` | Tổng ca hồi phục theo ngày |
| `02-21-2022.csv` | Snapshot US states (tham khảo) |

## Xử lý dữ liệu

1. Gộp theo `Country/Region` (cộng tất cả tỉnh/bang)
2. Lấy giá trị ngày mới nhất và ngày liền trước
3. `Active = Confirmed - Deaths - Recovered`
4. `DailyX = Value(today) - Value(yesterday)`

## OData Endpoint

```
GET /odata/CountryStats
GET /odata/CountryStats?$filter=CountryName eq 'US'
GET /odata/CountryStats?$orderby=Confirmed desc&$top=10
GET /odata/CountryStats?$select=CountryName,Confirmed,Deaths
```
