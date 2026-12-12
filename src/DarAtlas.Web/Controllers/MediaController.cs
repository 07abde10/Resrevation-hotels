using DarAtlas.Core;
using Microsoft.AspNetCore.Mvc;

namespace DarAtlas.Web.Controllers;

/// <summary>Serves room photos uploaded from the back-office (they live in the shared data folder).</summary>
[Route("media")]
public class MediaController : Controller
{
    [HttpGet("{file}")]
    [ResponseCache(Duration = 3600)]
    public IActionResult Get(string file)
    {
        var name = Path.GetFileName(file);
        var path = Path.Combine(AppPaths.ImagesDir, name);
        if (!System.IO.File.Exists(path)) return NotFound();

        var type = Path.GetExtension(name).ToLowerInvariant() switch
        {
            ".png" => "image/png",
            ".webp" => "image/webp",
            ".gif" => "image/gif",
            _ => "image/jpeg"
        };
        return PhysicalFile(path, type);
    }
}
