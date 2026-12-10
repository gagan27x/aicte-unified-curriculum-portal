using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Sih1465Portal.Models;
using Sih1465Portal.Services;

namespace Sih1465Portal.Pages.Admin;

public class InstitutesModel : PageModel
{
    private readonly DatabaseService _db;

    public InstitutesModel(DatabaseService db)
    {
        _db = db;
    }

    [BindProperty(SupportsGet = true)] public string? q { get; set; }
    public List<PortalUser> Institutes { get; private set; } = new();
    public List<InstituteCurriculum> CustomPlans { get; private set; } = new();

    public void OnGet()
    {
        Institutes = _db.GetInstitutes(q);
        CustomPlans = _db.GetInstituteCurricula();
    }
}
