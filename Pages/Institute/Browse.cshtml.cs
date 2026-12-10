using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Sih1465Portal.Models;
using Sih1465Portal.Services;

namespace Sih1465Portal.Pages.Institute;

public class BrowseModel : PageModel
{
    private readonly DatabaseService _db;

    public BrowseModel(DatabaseService db)
    {
        _db = db;
    }

    [BindProperty(SupportsGet = true)] public string? q { get; set; }
    [BindProperty(SupportsGet = true)] public int? course_id { get; set; }

    public List<ModelCurriculum> Models { get; private set; } = new();
    public List<Course> Courses { get; private set; } = new();

    public void OnGet()
    {
        Models = _db.GetModelCurricula(publishedOnly: true, courseId: course_id, q: q);
        Courses = _db.GetCourses();
    }

    public IActionResult OnPostAdopt(int id)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var uid))
            return Redirect("/Auth/Login");
        var user = _db.GetUserById(uid);
        if (user == null) return Redirect("/Auth/Login");

        var newId = _db.AdoptModelCurriculum(id, user);
        if (newId == null) return NotFound();

        TempData["FlashSuccess"] = "Model curriculum cloned into your institute workspace! You can now customize subjects and credits.";
        return Redirect($"/Institute/Customize/{newId}");
    }
}
