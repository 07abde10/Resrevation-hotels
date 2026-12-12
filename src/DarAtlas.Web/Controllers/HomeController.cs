using DarAtlas.Core.Data;
using DarAtlas.Web.Models;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace DarAtlas.Web.Controllers;

public class HomeController : Controller
{
    private readonly AppDbContext _db;

    public HomeController(AppDbContext db) => _db = db;

    [HttpGet("/")]
    public IActionResult Index()
    {
        var types = _db.RoomTypes.AsNoTracking()
            .Include(t => t.Images)
            .OrderBy(t => t.BasePrice)
            .ToList();

        return View(new HomeViewModel
        {
            Search = new StaySearch(),
            Rooms = types.Select(t => new RoomOffer { Type = t }).ToList(),
            RoomCount = _db.Rooms.Count()
        });
    }

    [Route("/erreur")]
    public IActionResult Error(int? code)
    {
        var feature = HttpContext.Features.Get<IExceptionHandlerPathFeature>();
        if (feature?.Error is not null)
            Log.Error(feature.Error, "Erreur sur {Path}", feature.Path);

        ViewBag.Code = code ?? 500;
        Response.StatusCode = code ?? 500;
        return View();
    }
}
