using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.Cookies;
using Sih1465Portal.Services;

var builder = WebApplication.CreateBuilder(args);

var dbPath = ResolveDatabasePath(builder.Configuration, builder.Environment.ContentRootPath);

builder.Services.AddSingleton(new DatabaseService(dbPath));
builder.Services.AddSingleton<PdfGeneratorService>();

builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Auth/Login";
        options.AccessDeniedPath = "/Auth/Login";
        options.ExpireTimeSpan = TimeSpan.FromHours(8);
    });

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("AdminOnly", policy => policy.RequireRole("admin"));
    options.AddPolicy("InstituteOnly", policy => policy.RequireRole("institute"));
});

builder.Services.AddRazorPages(options =>
{
    options.Conventions.AuthorizeFolder("/Admin", "AdminOnly");
    options.Conventions.AuthorizeFolder("/Institute", "InstituteOnly");
});

if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("ASPNETCORE_URLS")))
{
    var port = Environment.GetEnvironmentVariable("PORT");
    if (!string.IsNullOrEmpty(port))
    {
        builder.WebHost.UseUrls($"http://0.0.0.0:{port}");
    }
    else if (string.Equals(Environment.GetEnvironmentVariable("DOTNET_RUNNING_IN_CONTAINER"), "true", StringComparison.OrdinalIgnoreCase))
    {
        builder.WebHost.UseUrls("http://0.0.0.0:80");
    }
    else
    {
        builder.WebHost.UseUrls("http://127.0.0.1:5000");
    }
}

var app = builder.Build();

app.Services.GetRequiredService<DatabaseService>().Initialize();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
}

app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();

// Dynamic Course -> Branch JSON API
app.MapGet("/api/branches", (int? course_id, DatabaseService db) =>
{
    var branches = db.GetBranches(course_id);
    return Results.Json(branches.Select(b => new
    {
        id = b.Id,
        code = b.Code,
        name = b.Name,
        course_id = b.CourseId
    }));
});

// Model Curriculum PDF Export
app.MapGet("/curricula/{id:int}/pdf", (int id, DatabaseService db, PdfGeneratorService pdfService) =>
{
    var mc = db.GetModelCurriculumById(id);
    if (mc == null) return Results.NotFound();

    var subjects = db.GetModelSubjects(id);
    var grouped = DatabaseService.GroupBySemester(subjects);
    var pdfBytes = pdfService.GenerateCurriculumPdf(
        mc.Title,
        mc.CourseCode,
        mc.CourseName,
        mc.BranchCode,
        mc.BranchName,
        mc.AcademicYear,
        mc.Status,
        mc.Overview,
        grouped,
        isInstituteCustom: false
    );
    var filename = $"Model_Curriculum_{mc.CourseCode}_{mc.BranchCode}.pdf".Replace(" ", "_");
    return Results.File(pdfBytes, "application/pdf", filename);
});

// Institute Customized Curriculum PDF Export
app.MapGet("/institute/curricula/{id:int}/pdf", (int id, HttpContext ctx, DatabaseService db, PdfGeneratorService pdfService) =>
{
    if (ctx.User.Identity?.IsAuthenticated != true)
        return Results.Redirect("/Auth/Login");

    var ic = db.GetInstituteCurriculumById(id);
    if (ic == null) return Results.NotFound();

    var role = ctx.User.FindFirstValue(ClaimTypes.Role);
    var userIdStr = ctx.User.FindFirstValue(ClaimTypes.NameIdentifier);
    if (role != "admin" && (!int.TryParse(userIdStr, out var uid) || ic.InstituteUserId != uid))
        return Results.Forbid();

    var subjects = db.GetInstituteSubjects(id);
    var grouped = DatabaseService.GroupBySemester(subjects);
    var pdfBytes = pdfService.GenerateCurriculumPdf(
        ic.CustomTitle,
        ic.CourseCode,
        ic.CourseName,
        ic.BranchCode,
        ic.BranchName,
        ic.AcademicYear,
        ic.Status,
        ic.CustomizationNotes,
        grouped,
        isInstituteCustom: true,
        instituteName: ic.InstituteName,
        instituteCode: ic.InstituteCode,
        baseTitle: ic.BaseTitle
    );
    var filename = $"Customized_{ic.InstituteCode}_{ic.CourseCode}_{ic.BranchCode}.pdf".Replace(" ", "_");
    return Results.File(pdfBytes, "application/pdf", filename);
});

app.MapRazorPages();

app.Run();

static string ResolveDatabasePath(IConfiguration configuration, string contentRootPath)
{
    var configuredPath = configuration["DatabasePath"];
    if (!string.IsNullOrEmpty(configuredPath))
    {
        return configuredPath;
    }

    var localDbPath = Path.Combine(contentRootPath, "curriculum_portal.db");
    if (IsDirectoryWritable(contentRootPath))
    {
        return localDbPath;
    }

    // Fallback to writable temp storage in read-only container environments (e.g., Vercel)
    var tempDbPath = Path.Combine(Path.GetTempPath(), "curriculum_portal.db");
    if (!File.Exists(tempDbPath) && File.Exists(localDbPath))
    {
        File.Copy(localDbPath, tempDbPath);
    }
    return tempDbPath;
}

static bool IsDirectoryWritable(string dirPath)
{
    try
    {
        var testFile = Path.Combine(dirPath, $".write_test_{Guid.NewGuid():N}");
        using (File.Create(testFile, 1, FileOptions.DeleteOnClose)) { }
        return true;
    }
    catch
    {
        return false;
    }
}
