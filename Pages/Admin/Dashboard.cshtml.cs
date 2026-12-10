using Microsoft.AspNetCore.Mvc.RazorPages;
using Sih1465Portal.Models;
using Sih1465Portal.Services;

namespace Sih1465Portal.Pages.Admin;

public class DashboardModel : PageModel
{
    private readonly DatabaseService _db;

    public DashboardModel(DatabaseService db)
    {
        _db = db;
    }

    public PortalStats Stats { get; private set; } = new();
    public List<ModelCurriculum> RecentCurricula { get; private set; } = new();
    public List<PortalUser> RecentInstitutes { get; private set; } = new();

    public void OnGet()
    {
        Stats = _db.GetStats();
        RecentCurricula = _db.GetModelCurricula(publishedOnly: false, limit: 6, descOrder: true);
        RecentInstitutes = _db.GetInstitutes(limit: 5);
    }
}
