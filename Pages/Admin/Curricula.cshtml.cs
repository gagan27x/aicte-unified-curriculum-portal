using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Sih1465Portal.Models;
using Sih1465Portal.Services;

namespace Sih1465Portal.Pages.Admin;

public class CurriculaModel : PageModel
{
    private readonly DatabaseService _db;

    public CurriculaModel(DatabaseService db)
    {
        _db = db;
    }

    [BindProperty(SupportsGet = true)] public int? course_id { get; set; }
    [BindProperty(SupportsGet = true)] public string? q { get; set; }

    public List<ModelCurriculum> Curricula { get; private set; } = new();
    public List<Course> Courses { get; private set; } = new();
    public List<Branch> Branches { get; private set; } = new();

    public void OnGet()
    {
        Curricula = _db.GetModelCurricula(publishedOnly: false, courseId: course_id, q: q, descOrder: true);
        Courses = _db.GetCourses();
        Branches = _db.GetBranches();
    }

    public IActionResult OnPostCreate(int course_id, int branch_id, string title, string academic_year, string version, string status, string? overview)
    {
        if (course_id <= 0 || branch_id <= 0 || string.IsNullOrWhiteSpace(title))
        {
            TempData["FlashDanger"] = "Course, Branch, and Curriculum Title are required.";
            return RedirectToPage();
        }

        var uidStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var uid = int.TryParse(uidStr, out var parsed) ? parsed : 1;
        var newId = _db.CreateModelCurriculum(course_id, branch_id, title, academic_year, version, status, overview, uid);
        TempData["FlashSuccess"] = "Model curriculum created! Add semester-wise subjects below.";
        return Redirect($"/Admin/ManageCurriculum/{newId}");
    }

    public IActionResult OnPostEdit(int id, string title, string academic_year, string version, string status, string? overview)
    {
        if (string.IsNullOrWhiteSpace(title))
            TempData["FlashDanger"] = "Curriculum title is required.";
        else
        {
            _db.UpdateModelCurriculum(id, title, academic_year, version, status, overview);
            TempData["FlashSuccess"] = "Curriculum metadata updated.";
        }
        return RedirectToPage();
    }

    public IActionResult OnPostDelete(int id)
    {
        _db.DeleteModelCurriculum(id);
        TempData["FlashInfo"] = "Model curriculum deleted.";
        return RedirectToPage();
    }
}
