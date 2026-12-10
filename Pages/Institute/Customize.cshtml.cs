using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Sih1465Portal.Models;
using Sih1465Portal.Services;

namespace Sih1465Portal.Pages.Institute;

public class CustomizeModel : PageModel
{
    private readonly DatabaseService _db;

    public CustomizeModel(DatabaseService db)
    {
        _db = db;
    }

    public InstituteCurriculum InstCurr { get; private set; } = new();
    public Dictionary<int, List<SubjectItem>> GroupedSubjects { get; private set; } = new();
    public Dictionary<int, double> SemCredits { get; private set; } = new();
    public double TotalCredits { get; private set; }
    public double BaseCredits { get; private set; }
    public int TotalSubjects { get; private set; }
    public int CustomizedCount { get; private set; }
    [BindProperty(SupportsGet = true)] public int? sem { get; set; }

    public IActionResult OnGet(int id)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var uid))
            return Redirect("/Auth/Login");

        var ic = _db.GetInstituteCurriculumById(id);
        if (ic == null || ic.InstituteUserId != uid) return NotFound();

        InstCurr = ic;
        var subjects = _db.GetInstituteSubjects(id);
        TotalSubjects = subjects.Count;
        CustomizedCount = subjects.Count(s => s.IsCustomized);
        GroupedSubjects = DatabaseService.GroupBySemester(subjects);
        SemCredits = GroupedSubjects.ToDictionary(kv => kv.Key, kv => kv.Value.Sum(s => s.Credits));
        TotalCredits = SemCredits.Values.Sum();
        BaseCredits = ic.BaseCurriculumId.HasValue ? _db.GetModelTotalCredits(ic.BaseCurriculumId.Value) : 0.0;
        return Page();
    }

    public IActionResult OnPostUpdateMeta(int id, string custom_title, string academic_year, string status, string? customization_notes)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var uid))
            return Redirect("/Auth/Login");

        if (string.IsNullOrWhiteSpace(custom_title))
            TempData["FlashDanger"] = "Curriculum title cannot be empty.";
        else
        {
            _db.UpdateInstituteCurriculumMeta(id, uid, custom_title, academic_year, status, customization_notes);
            TempData["FlashSuccess"] = "Customized curriculum details saved.";
        }
        return Redirect($"/Institute/Customize/{id}");
    }

    public IActionResult OnPostAddSubject(int id, int semester, string subject_code, string subject_name, string category,
        int lecture_hours, int tutorial_hours, int practical_hours, double credits, string syllabus, string course_outcomes, bool is_elective)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var uid))
            return Redirect("/Auth/Login");

        var ic = _db.GetInstituteCurriculumById(id);
        if (ic == null || ic.InstituteUserId != uid) return NotFound();

        if (string.IsNullOrWhiteSpace(subject_code) || string.IsNullOrWhiteSpace(subject_name) ||
            string.IsNullOrWhiteSpace(syllabus) || string.IsNullOrWhiteSpace(course_outcomes))
        {
            TempData["FlashDanger"] = "Please fill in Subject Code, Name, Syllabus, and Course Outcomes.";
        }
        else
        {
            _db.AddInstituteSubject(id, semester, subject_code, subject_name, category, lecture_hours, tutorial_hours, practical_hours, credits, syllabus, course_outcomes, is_elective);
            TempData["FlashSuccess"] = $"Added custom subject '{subject_code.Trim().ToUpperInvariant()}' to Semester {semester}.";
        }
        return Redirect($"/Institute/Customize/{id}?sem={semester}");
    }

    public IActionResult OnPostEditSubject(int id, int subject_id, int semester, string subject_code, string subject_name, string category,
        int lecture_hours, int tutorial_hours, int practical_hours, double credits, string syllabus, string course_outcomes, bool is_elective)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var uid))
            return Redirect("/Auth/Login");

        if (string.IsNullOrWhiteSpace(subject_code) || string.IsNullOrWhiteSpace(subject_name) ||
            string.IsNullOrWhiteSpace(syllabus) || string.IsNullOrWhiteSpace(course_outcomes))
        {
            TempData["FlashDanger"] = "All subject fields are required.";
        }
        else if (_db.UpdateInstituteSubject(subject_id, uid, semester, subject_code, subject_name, category, lecture_hours, tutorial_hours, practical_hours, credits, syllabus, course_outcomes, is_elective))
        {
            TempData["FlashSuccess"] = $"Customized subject '{subject_code.Trim().ToUpperInvariant()}' saved.";
        }
        return Redirect($"/Institute/Customize/{id}?sem={semester}");
    }

    public IActionResult OnPostDeleteSubject(int id, int subject_id)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var uid))
            return Redirect("/Auth/Login");

        if (_db.DeleteInstituteSubject(subject_id, uid))
            TempData["FlashInfo"] = "Subject removed from customized curriculum.";
        return Redirect($"/Institute/Customize/{id}");
    }
}
