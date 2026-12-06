using System.Text.Json;
using System.Text.Json.Serialization;

namespace ByoTracker.Api.Services;

public record AirportOptionDto(
    string Code,
    string Name,
    string City,
    string Country,
    string Label
);

public record CityOptionDto(
    string City,
    string Country,
    string Label
);

public interface IAirportLookupService
{
    List<AirportOptionDto> SearchAirports(string? search, string? city, int limit = 50);
    List<CityOptionDto> SearchCities(string? search, int limit = 50);
}

public sealed class AirportLookupService : IAirportLookupService
{
    private sealed class RawAirport
    {
        [JsonPropertyName("c")] public string Code { get; set; } = string.Empty;
        [JsonPropertyName("n")] public string Name { get; set; } = string.Empty;
        [JsonPropertyName("m")] public string City { get; set; } = string.Empty;
        [JsonPropertyName("k")] public string Country { get; set; } = string.Empty;
        [JsonPropertyName("p")] public int Priority { get; set; }
    }

    private sealed record IndexedAirport(
        string Code,
        string Name,
        string City,
        string Country,
        string Label,
        int Priority
    );

    private sealed record IndexedCity(
        string City,
        string Country,
        string Label,
        int BestPriority
    );

    private readonly List<IndexedAirport> _airports;
    private readonly List<IndexedCity> _cities;

    public AirportLookupService(IHostEnvironment env)
    {
        var candidatePaths = new[]
        {
            Path.Combine(env.ContentRootPath, "Data", "SeedData", "airports.json"),
            Path.Combine(AppContext.BaseDirectory, "Data", "SeedData", "airports.json"),
        };

        var filePath = candidatePaths.FirstOrDefault(File.Exists);
        var raw = filePath != null
            ? JsonSerializer.Deserialize<List<RawAirport>>(File.ReadAllText(filePath)) ?? new List<RawAirport>()
            : new List<RawAirport>();

        _airports = raw
            .Where(a => !string.IsNullOrWhiteSpace(a.Code) && !string.IsNullOrWhiteSpace(a.Name))
            .OrderBy(a => a.Priority)
            .ThenBy(a => a.Code, StringComparer.OrdinalIgnoreCase)
            .Select(a => new IndexedAirport(
                a.Code.Trim(),
                a.Name.Trim(),
                a.City.Trim(),
                a.Country.Trim(),
                $"{a.Code.Trim()} - {a.Name.Trim()}",
                a.Priority))
            .ToList();

        var cityMap = new Dictionary<string, IndexedCity>(StringComparer.OrdinalIgnoreCase);
        foreach (var a in _airports)
        {
            if (string.IsNullOrWhiteSpace(a.City)) continue;
            var key = $"{a.City}|{a.Country}";
            if (!cityMap.TryGetValue(key, out var existing))
            {
                cityMap[key] = new IndexedCity(a.City, a.Country, $"{a.City}, {a.Country}", a.Priority);
            }
            else if (a.Priority < existing.BestPriority)
            {
                cityMap[key] = existing with { BestPriority = a.Priority };
            }
        }

        // Ensure Indonesian major non-airport event cities (e.g. Salatiga) are also searchable
        var extraCities = new (string City, string Country, int Priority)[]
        {
            ("Salatiga", "Indonesia", 2),
            ("Bogor", "Indonesia", 2),
            ("Depok", "Indonesia", 2),
            ("Bekasi", "Indonesia", 2),
            ("Tangerang", "Indonesia", 2),
            ("Cirebon", "Indonesia", 3),
            ("Magelang", "Indonesia", 3),
            ("Ubud", "Indonesia", 2),
        };
        foreach (var (city, country, prio) in extraCities)
        {
            var key = $"{city}|{country}";
            if (!cityMap.ContainsKey(key))
            {
                cityMap[key] = new IndexedCity(city, country, $"{city}, {country}", prio);
            }
        }

        _cities = cityMap.Values
            .OrderBy(c => c.BestPriority)
            .ThenBy(c => c.City, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public List<AirportOptionDto> SearchAirports(string? search, string? city, int limit = 50)
    {
        var capped = Math.Clamp(limit, 1, 100);
        var q = search?.Trim() ?? string.Empty;
        var cityFilter = city?.Trim() ?? string.Empty;

        IEnumerable<IndexedAirport> query = _airports;
        if (!string.IsNullOrEmpty(q))
        {
            query = query
                .Where(a =>
                    a.Code.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                    a.Name.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                    a.City.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                    a.Country.Contains(q, StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(a => a.Code.Equals(q, StringComparison.OrdinalIgnoreCase))
                .ThenByDescending(a => a.Code.StartsWith(q, StringComparison.OrdinalIgnoreCase))
                .ThenByDescending(a => !string.IsNullOrEmpty(cityFilter) && a.City.Contains(cityFilter, StringComparison.OrdinalIgnoreCase))
                .ThenBy(a => a.Priority)
                .ThenBy(a => a.Code, StringComparer.OrdinalIgnoreCase);
        }
        else if (!string.IsNullOrEmpty(cityFilter))
        {
            query = query
                .OrderByDescending(a => a.City.Equals(cityFilter, StringComparison.OrdinalIgnoreCase))
                .ThenByDescending(a => a.City.Contains(cityFilter, StringComparison.OrdinalIgnoreCase))
                .ThenBy(a => a.Priority)
                .ThenBy(a => a.Code, StringComparer.OrdinalIgnoreCase);
        }

        return query
            .Take(capped)
            .Select(a => new AirportOptionDto(a.Code, a.Name, a.City, a.Country, a.Label))
            .ToList();
    }

    public List<CityOptionDto> SearchCities(string? search, int limit = 50)
    {
        var capped = Math.Clamp(limit, 1, 100);
        var q = search?.Trim() ?? string.Empty;

        IEnumerable<IndexedCity> query = _cities;
        if (!string.IsNullOrEmpty(q))
        {
            query = query
                .Where(c =>
                    c.City.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                    c.Country.Contains(q, StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(c => c.City.Equals(q, StringComparison.OrdinalIgnoreCase))
                .ThenByDescending(c => c.City.StartsWith(q, StringComparison.OrdinalIgnoreCase))
                .ThenBy(c => c.BestPriority)
                .ThenBy(c => c.City, StringComparer.OrdinalIgnoreCase);
        }

        return query
            .Take(capped)
            .Select(c => new CityOptionDto(c.City, c.Country, c.Label))
            .ToList();
    }
}
