namespace Sih1465Portal.Models;

public static class ProjectMetadata
{
    public const string ProjectId = "SIH1465";
    public const string ProjectTitle = "A Unified Portal for Developing a Model Curriculum for All AICTE-Approved Institutes";
    public const string Organization = "AICTE (Prototype Demonstration)";
    public static readonly string[] TeamMembers =
    [
        "Gagandeep Singh",
        "Parambir Singh"
    ];
}

public class PortalUser
{
    public int Id { get; set; }
    public string FullName { get; set; } = "";
    public string Email { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public string Role { get; set; } = "institute";
    public string? InstituteName { get; set; }
    public string? InstituteCode { get; set; }
    public string? City { get; set; }
    public string? State { get; set; }
    public string? AffiliatedUniversity { get; set; }
    public string CreatedAt { get; set; } = "";
    public int AdoptedCount { get; set; }
}

public class Course
{
    public int Id { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string Level { get; set; } = "Undergraduate";
    public int DurationYears { get; set; } = 4;
    public int TotalSemesters { get; set; } = 8;
    public int RecommendedCredits { get; set; } = 160;
    public string? Description { get; set; }
    public int BranchCount { get; set; }
    public int CurriculumCount { get; set; }
}

public class Branch
{
    public int Id { get; set; }
    public int CourseId { get; set; }
    public string CourseCode { get; set; } = "";
    public string CourseName { get; set; } = "";
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public int CurriculumCount { get; set; }
}

public class ModelCurriculum
{
    public int Id { get; set; }
    public int CourseId { get; set; }
    public int BranchId { get; set; }
    public string CourseCode { get; set; } = "";
    public string CourseName { get; set; } = "";
    public int TotalSemesters { get; set; } = 8;
    public int RecommendedCredits { get; set; } = 160;
    public string BranchCode { get; set; } = "";
    public string BranchName { get; set; } = "";
    public string Title { get; set; } = "";
    public string AcademicYear { get; set; } = "2025-26";
    public string Version { get; set; } = "1.0";
    public string Status { get; set; } = "Published";
    public string? Overview { get; set; }
    public int SubjectCount { get; set; }
    public double TotalCredits { get; set; }
}

public class SubjectItem
{
    public int Id { get; set; }
    public int ParentCurriculumId { get; set; }
    public int? BaseSubjectId { get; set; }
    public int Semester { get; set; }
    public string SubjectCode { get; set; } = "";
    public string SubjectName { get; set; } = "";
    public string Category { get; set; } = "PCC";
    public int LectureHours { get; set; }
    public int TutorialHours { get; set; }
    public int PracticalHours { get; set; }
    public double Credits { get; set; }
    public string Syllabus { get; set; } = "";
    public string CourseOutcomes { get; set; } = "";
    public bool IsElective { get; set; }
    public bool IsCustomized { get; set; }
}

public class InstituteCurriculum
{
    public int Id { get; set; }
    public int InstituteUserId { get; set; }
    public int? BaseCurriculumId { get; set; }
    public int CourseId { get; set; }
    public int BranchId { get; set; }
    public string CourseCode { get; set; } = "";
    public string CourseName { get; set; } = "";
    public int TotalSemesters { get; set; } = 8;
    public int RecommendedCredits { get; set; } = 160;
    public string BranchCode { get; set; } = "";
    public string BranchName { get; set; } = "";
    public string CustomTitle { get; set; } = "";
    public string AcademicYear { get; set; } = "2025-26";
    public string? CustomizationNotes { get; set; }
    public string Status { get; set; } = "Draft";
    public string? BaseTitle { get; set; }
    public string? InstituteName { get; set; }
    public string? InstituteCode { get; set; }
    public int SubjectCount { get; set; }
    public int CustomizedSubjects { get; set; }
    public double TotalCredits { get; set; }
}

public class PortalStats
{
    public int Courses { get; set; }
    public int Branches { get; set; }
    public int Curricula { get; set; }
    public int PublishedCurricula { get; set; }
    public int Subjects { get; set; }
    public int Institutes { get; set; }
    public int CustomCurricula { get; set; }
}
