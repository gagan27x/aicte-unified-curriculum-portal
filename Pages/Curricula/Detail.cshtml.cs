using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Sih1465Portal.Models;
using Sih1465Portal.Services;

namespace Sih1465Portal.Pages.Curricula;

public class DetailModel : PageModel
{
    private readonly DatabaseService _db;

    public DetailModel(DatabaseService db)
    {
        _db = db;
    }

    public ModelCurriculum Curriculum { get; private set; } = new();
    public Dictionary<int, List<SubjectItem>> GroupedSubjects { get; private set; } = new();
    public Dictionary<int, double> SemCredits { get; private set; } = new();
    public double TotalCredits { get; private set; }
    public int TotalSubjects { get; private set; }

    public IActionResult OnGet(int id)
    {
        var mc = _db.GetModelCurriculumById(id);
        if (mc == null) return NotFound();
        if (mc.Status != "Published" && !User.IsInRole("admin")) return NotFound();

        Curriculum = mc;
        var subjects = _db.GetModelSubjects(id);
        TotalSubjects = subjects.Count;
        GroupedSubjects = DatabaseService.GroupBySemester(subjects);
        SemCredits = GroupedSubjects.ToDictionary(kv => kv.Key, kv => kv.Value.Sum(s => s.Credits));
        TotalCredits = SemCredits.Values.Sum();
        return Page();
    }

    public IActionResult OnPostAdopt(int id)
    {
        if (!User.IsInRole("institute"))
            return Redirect("/Auth/Login");

        var uidStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!int.TryParse(uidStr, out var uid)) return Redirect("/Auth/Login");
        var user = _db.GetUserById(uid);
        if (user == null) return Redirect("/Auth/Login");

        var newId = _db.AdoptModelCurriculum(id, user);
        if (newId == null) return NotFound();

        TempData["FlashSuccess"] = "Model curriculum cloned into your institute workspace! You can now customize subjects and credits.";
        return Redirect($"/Institute/Customize/{newId}");
    }
}
