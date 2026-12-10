using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Sih1465Portal.Models;
using Sih1465Portal.Services;

namespace Sih1465Portal.Pages.Institute;

public class DashboardModel : PageModel
{
    private readonly DatabaseService _db;

    public DashboardModel(DatabaseService db)
    {
        _db = db;
    }

    public PortalUser CurrentUser { get; private set; } = new();
    public List<InstituteCurriculum> MyCurricula { get; private set; } = new();
    public int AdoptedCount { get; private set; }
    public int ActiveCount { get; private set; }
    public int CustomizedSubjects { get; private set; }
    public int AvailableModels { get; private set; }

    public IActionResult OnGet()
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var uid))
            return Redirect("/Auth/Login");
        var user = _db.GetUserById(uid);
        if (user == null) return Redirect("/Auth/Login");

        CurrentUser = user;
        MyCurricula = _db.GetInstituteCurricula(uid);
        AdoptedCount = MyCurricula.Count;
        ActiveCount = MyCurricula.Count(c => c.Status == "Active");
        CustomizedSubjects = MyCurricula.Sum(c => c.CustomizedSubjects);
        AvailableModels = _db.GetStats().PublishedCurricula;
        return Page();
    }

    public IActionResult OnPostDelete(int id)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var uid))
            return Redirect("/Auth/Login");
        _db.DeleteInstituteCurriculum(id, uid);
        TempData["FlashInfo"] = "Customized curriculum deleted.";
        return RedirectToPage();
    }
}
