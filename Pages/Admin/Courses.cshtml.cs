using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Sih1465Portal.Models;
using Sih1465Portal.Services;

namespace Sih1465Portal.Pages.Admin;

public class CoursesModel : PageModel
{
    private readonly DatabaseService _db;

    public CoursesModel(DatabaseService db)
    {
        _db = db;
    }

    [BindProperty(SupportsGet = true)] public string? q { get; set; }
    public List<Course> Courses { get; private set; } = new();

    public void OnGet()
    {
        Courses = _db.GetCourses(q);
    }

    public IActionResult OnPostCreate(string code, string name, string level, int duration_years, int total_semesters, int recommended_credits, string? description)
    {
        if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(name))
        {
            TempData["FlashDanger"] = "Course code and course name are required.";
        }
        else if (_db.CreateCourse(code, name, level, duration_years, total_semesters, recommended_credits, description))
        {
            TempData["FlashSuccess"] = $"Course '{name.Trim()}' created successfully.";
        }
        else
        {
            TempData["FlashDanger"] = $"Course code '{code.Trim().ToUpperInvariant()}' already exists.";
        }
        return RedirectToPage();
    }

    public IActionResult OnPostEdit(int id, string code, string name, string level, int duration_years, int total_semesters, int recommended_credits, string? description)
    {
        if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(name))
            TempData["FlashDanger"] = "Course code and name cannot be empty.";
        else if (_db.UpdateCourse(id, code, name, level, duration_years, total_semesters, recommended_credits, description))
            TempData["FlashSuccess"] = "Course updated successfully.";
        else
            TempData["FlashDanger"] = "Could not update course (duplicate code).";
        return RedirectToPage();
    }

    public IActionResult OnPostDelete(int id)
    {
        _db.DeleteCourse(id);
        TempData["FlashInfo"] = "Course and its associated branches/curricula were removed.";
        return RedirectToPage();
    }
}
