using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Sih1465Portal.Models;
using Sih1465Portal.Services;

namespace Sih1465Portal.Pages.Admin;

public class ManageCurriculumModel : PageModel
{
    private readonly DatabaseService _db;

    public ManageCurriculumModel(DatabaseService db)
    {
        _db = db;
    }

    public ModelCurriculum Curriculum { get; private set; } = new();
    public Dictionary<int, List<SubjectItem>> GroupedSubjects { get; private set; } = new();
    public Dictionary<int, double> SemCredits { get; private set; } = new();
    public double TotalCredits { get; private set; }
    public int TotalSubjects { get; private set; }
    [BindProperty(SupportsGet = true)] public int? sem { get; set; }

    public IActionResult OnGet(int id)
    {
        var mc = _db.GetModelCurriculumById(id);
        if (mc == null) return NotFound();

        Curriculum = mc;
        var subjects = _db.GetModelSubjects(id);
        TotalSubjects = subjects.Count;
        GroupedSubjects = DatabaseService.GroupBySemester(subjects);
        SemCredits = GroupedSubjects.ToDictionary(kv => kv.Key, kv => kv.Value.Sum(s => s.Credits));
        TotalCredits = SemCredits.Values.Sum();
        return Page();
    }

    public IActionResult OnPostAddSubject(int id, int semester, string subject_code, string subject_name, string category,
        int lecture_hours, int tutorial_hours, int practical_hours, double credits, string syllabus, string course_outcomes, bool is_elective)
    {
        if (string.IsNullOrWhiteSpace(subject_code) || string.IsNullOrWhiteSpace(subject_name) ||
            string.IsNullOrWhiteSpace(syllabus) || string.IsNullOrWhiteSpace(course_outcomes))
        {
            TempData["FlashDanger"] = "Subject Code, Name, Syllabus, and Course Outcomes are all required.";
        }
        else
        {
            _db.AddModelSubject(id, semester, subject_code, subject_name, category, lecture_hours, tutorial_hours, practical_hours, credits, syllabus, course_outcomes, is_elective);
            TempData["FlashSuccess"] = $"Subject '{subject_code.Trim().ToUpperInvariant()} - {subject_name.Trim()}' added to Semester {semester}.";
        }
        return Redirect($"/Admin/ManageCurriculum/{id}?sem={semester}");
    }

    public IActionResult OnPostEditSubject(int id, int subject_id, int semester, string subject_code, string subject_name, string category,
        int lecture_hours, int tutorial_hours, int practical_hours, double credits, string syllabus, string course_outcomes, bool is_elective)
    {
        if (string.IsNullOrWhiteSpace(subject_code) || string.IsNullOrWhiteSpace(subject_name) ||
            string.IsNullOrWhiteSpace(syllabus) || string.IsNullOrWhiteSpace(course_outcomes))
        {
            TempData["FlashDanger"] = "All subject fields including syllabus and course outcomes are required.";
        }
        else
        {
            _db.UpdateModelSubject(subject_id, semester, subject_code, subject_name, category, lecture_hours, tutorial_hours, practical_hours, credits, syllabus, course_outcomes, is_elective);
            TempData["FlashSuccess"] = $"Updated subject '{subject_code.Trim().ToUpperInvariant()}'.";
        }
        return Redirect($"/Admin/ManageCurriculum/{id}?sem={semester}");
    }

    public IActionResult OnPostDeleteSubject(int id, int subject_id)
    {
        _db.DeleteModelSubject(subject_id);
        TempData["FlashInfo"] = "Subject removed from curriculum.";
        return Redirect($"/Admin/ManageCurriculum/{id}");
    }
}
