using CovidVisualization.API.Data;
using CovidVisualization.API.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OData.Query;
using Microsoft.AspNetCore.OData.Routing.Controllers;

namespace CovidVisualization.API.Controllers;

public class CountryStatsController : ODataController
{
    private readonly CovidDbContext _context;

    public CountryStatsController(CovidDbContext context)
    {
        _context = context;
    }

    [EnableQuery]
    public IQueryable<CountryStat> Get()
    {
        return _context.CountryStats.AsQueryable();
    }
}
