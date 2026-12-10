using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Sih1465Portal.Models;
using Sih1465Portal.Services;

namespace Sih1465Portal.Pages.Admin;

public class BranchesModel : PageModel
{
    private readonly DatabaseService _db;

    public BranchesModel(DatabaseService db)
    {
        _db = db;
    }

    [BindProperty(SupportsGet = true)] public int? course_id { get; set; }
    [BindProperty(SupportsGet = true)] public string? q { get; set; }

    public List<Branch> Branches { get; private set; } = new();
    public List<Course> Courses { get; private set; } = new();

    public void OnGet()
    {
        Branches = _db.GetBranches(course_id, q);
        Courses = _db.GetCourses();
    }

    public IActionResult OnPostCreate(int course_id, string code, string name, string? description)
    {
        if (course_id <= 0 || string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(name))
            TempData["FlashDanger"] = "Course, branch code, and branch name are required.";
        else if (_db.CreateBranch(course_id, code, name, description))
            TempData["FlashSuccess"] = $"Branch '{name.Trim()}' added successfully.";
        else
            TempData["FlashDanger"] = $"Branch code '{code.Trim().ToUpperInvariant()}' already exists for the selected course.";
        return RedirectToPage();
    }

    public IActionResult OnPostEdit(int id, int course_id, string code, string name, string? description)
    {
        if (course_id <= 0 || string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(name))
            TempData["FlashDanger"] = "Course, branch code, and name are required.";
        else if (_db.UpdateBranch(id, course_id, code, name, description))
            TempData["FlashSuccess"] = "Branch updated successfully.";
        else
            TempData["FlashDanger"] = "Could not update branch (duplicate code under course).";
        return RedirectToPage();
    }

    public IActionResult OnPostDelete(int id)
    {
        _db.DeleteBranch(id);
        TempData["FlashInfo"] = "Branch deleted.";
        return RedirectToPage();
    }
}
