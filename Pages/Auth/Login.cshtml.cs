using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Sih1465Portal.Services;

namespace Sih1465Portal.Pages.Auth;

public class LoginModel : PageModel
{
    private readonly DatabaseService _db;

    public LoginModel(DatabaseService db)
    {
        _db = db;
    }

    [BindProperty] public string Email { get; set; } = "";
    [BindProperty] public string Password { get; set; } = "";

    public IActionResult OnGet()
    {
        if (User.Identity?.IsAuthenticated == true)
            return Redirect(User.IsInRole("admin") ? "/Admin/Dashboard" : "/Institute/Dashboard");
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(string? returnUrl = null)
    {
        var user = _db.GetUserByEmail(Email);
        if (user == null || !PasswordHelper.VerifyPassword(Password, user.PasswordHash))
        {
            TempData["FlashDanger"] = "Invalid email or password. Please verify your credentials or use a demo account.";
            return Page();
        }

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Name, user.FullName),
            new(ClaimTypes.Email, user.Email),
            new(ClaimTypes.Role, user.Role)
        };
        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(identity));

        TempData["FlashSuccess"] = $"Welcome back, {user.FullName}!";
        if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
            return Redirect(returnUrl);

        return Redirect(user.Role == "admin" ? "/Admin/Dashboard" : "/Institute/Dashboard");
    }
}
