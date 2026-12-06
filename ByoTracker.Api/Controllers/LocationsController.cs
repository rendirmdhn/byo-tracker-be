using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ByoTracker.Api.Services;

namespace ByoTracker.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[AllowAnonymous]
public class LocationsController : ControllerBase
{
    private readonly IAirportLookupService _airports;

    public LocationsController(IAirportLookupService airports)
    {
        _airports = airports;
    }

    [HttpGet("airports")]
    public ActionResult<List<AirportOptionDto>> GetAirports(
        [FromQuery] string? search,
        [FromQuery] string? city,
        [FromQuery] int limit = 50)
        => Ok(_airports.SearchAirports(search, city, limit));

    [HttpGet("cities")]
    public ActionResult<List<CityOptionDto>> GetCities(
        [FromQuery] string? search,
        [FromQuery] int limit = 50)
        => Ok(_airports.SearchCities(search, limit));
}
