using Microsoft.AspNetCore.Mvc.RazorPages;
using Sih1465Portal.Models;
using Sih1465Portal.Services;

namespace Sih1465Portal.Pages;

public class IndexModel : PageModel
{
    private readonly DatabaseService _db;

    public IndexModel(DatabaseService db)
    {
        _db = db;
    }

    public PortalStats Stats { get; private set; } = new();
    public List<ModelCurriculum> FeaturedCurricula { get; private set; } = new();

    public void OnGet()
    {
        Stats = _db.GetStats();
        FeaturedCurricula = _db.GetModelCurricula(publishedOnly: true, limit: 6);
    }
}
