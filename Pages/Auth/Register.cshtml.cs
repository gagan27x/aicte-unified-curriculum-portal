using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Sih1465Portal.Services;

namespace Sih1465Portal.Pages.Auth;

public class RegisterModel : PageModel
{
    private readonly DatabaseService _db;

    public RegisterModel(DatabaseService db)
    {
        _db = db;
    }

    [BindProperty] public string Role { get; set; } = "institute";
    [BindProperty] public string FullName { get; set; } = "";
    [BindProperty] public string Email { get; set; } = "";
    [BindProperty] public string? InstituteName { get; set; }
    [BindProperty] public string? InstituteCode { get; set; }
    [BindProperty] public string? City { get; set; }
    [BindProperty] public string? State { get; set; }
    [BindProperty] public string? AffiliatedUniversity { get; set; }
    [BindProperty] public string Password { get; set; } = "";
    [BindProperty] public string ConfirmPassword { get; set; } = "";

    public IActionResult OnGet()
    {
        if (User.Identity?.IsAuthenticated == true)
            return Redirect(User.IsInRole("admin") ? "/Admin/Dashboard" : "/Institute/Dashboard");
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        var role = Role == "admin" ? "admin" : "institute";
        if (string.IsNullOrWhiteSpace(FullName) || string.IsNullOrWhiteSpace(Email) || string.IsNullOrWhiteSpace(Password))
        {
            TempData["FlashDanger"] = "Full name, email, and password are required.";
            return Page();
        }
        if (Password.Length < 6)
        {
            TempData["FlashDanger"] = "Password must be at least 6 characters long.";
            return Page();
        }
        if (Password != ConfirmPassword)
        {
            TempData["FlashDanger"] = "Passwords do not match.";
            return Page();
        }
        if (role == "institute" && (string.IsNullOrWhiteSpace(InstituteName) || string.IsNullOrWhiteSpace(InstituteCode)))
        {
            TempData["FlashDanger"] = "Institute Name and Institute Code are required for institute accounts.";
            return Page();
        }
        if (_db.GetUserByEmail(Email) != null)
        {
            TempData["FlashDanger"] = "An account with this email already exists.";
            return Page();
        }

        var instName = role == "admin" && string.IsNullOrWhiteSpace(InstituteName)
            ? "Curriculum Administration Cell (Prototype)"
            : InstituteName?.Trim();
        var instCode = role == "admin" && string.IsNullOrWhiteSpace(InstituteCode)
            ? "DEMO-ADMIN"
            : InstituteCode?.Trim();

        var newId = _db.CreateUser(FullName, Email, Password, role, instName, instCode, City, State, AffiliatedUniversity);

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, newId.ToString()),
            new(ClaimTypes.Name, FullName.Trim()),
            new(ClaimTypes.Email, Email.Trim().ToLowerInvariant()),
            new(ClaimTypes.Role, role)
        };
        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(identity));

        TempData["FlashSuccess"] = $"Account registered successfully! Welcome to the {Sih1465Portal.Models.ProjectMetadata.ProjectId} Portal.";
        return Redirect(role == "admin" ? "/Admin/Dashboard" : "/Institute/Dashboard");
    }
}
