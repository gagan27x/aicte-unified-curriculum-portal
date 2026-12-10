using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Sih1465Portal.Models;
using Sih1465Portal.Services;

namespace Sih1465Portal.Pages.Curricula;

public class ExploreModel : PageModel
{
    private readonly DatabaseService _db;

    public ExploreModel(DatabaseService db)
    {
        _db = db;
    }

    [BindProperty(SupportsGet = true)] public string? q { get; set; }
    [BindProperty(SupportsGet = true)] public int? course_id { get; set; }
    [BindProperty(SupportsGet = true)] public int? branch_id { get; set; }
    [BindProperty(SupportsGet = true)] public string? academic_year { get; set; }

    public List<ModelCurriculum> Curricula { get; private set; } = new();
    public List<Course> Courses { get; private set; } = new();
    public List<Branch> Branches { get; private set; } = new();
    public List<string> Years { get; private set; } = new();

    public void OnGet()
    {
        Curricula = _db.GetModelCurricula(publishedOnly: true, courseId: course_id, branchId: branch_id, academicYear: academic_year, q: q);
        Courses = _db.GetCourses();
        Branches = _db.GetBranches(course_id);
        Years = _db.GetPublishedAcademicYears();
    }
}
