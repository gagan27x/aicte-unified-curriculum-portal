# SIH1465 — Unified Model Curriculum Portal (C# ASP.NET Core Prototype)

**Project ID:** SIH1465  
**Project Title:** A Unified Portal for Developing a Model Curriculum for All AICTE-Approved Institutes  
**Team Members:**
1. Gagandeep Singh
2. Parambir Singh

> **Demonstration Disclaimer:** This project is an academic Smart India Hackathon prototype populated with sample demonstration data. It is not officially affiliated with or integrated into AICTE production systems.

---

## Technology Stack
- **Backend:** C#, ASP.NET Core (.NET 10) Razor Pages + Minimal API endpoints
- **Database:** SQLite (`curriculum_portal.db` via `Microsoft.Data.Sqlite`, auto-created and seeded on startup)
- **Frontend:** Razor HTML5, CSS3 (Blue & White academic theme), Vanilla JavaScript (`wwwroot/`)
- **PDF Export:** Built-in pure-C# multi-page PDF generator (`Services/PdfGeneratorService.cs`)

---

## How to Run the Project

1. **Open PowerShell** in the project folder (`EMSM`):
   ```powershell
   cd c:\Users\hp\OneDrive\Desktop\EMSM
   ```
2. **Stop any old process on port 5000** (if you had an earlier server running):
   - Press `Ctrl + C` in the old terminal, or run:
     ```powershell
     Get-NetTCPConnection -LocalPort 5000 -ErrorAction SilentlyContinue | ForEach-Object { Stop-Process -Id $_.OwningProcess -Force }
     ```
3. **Run the C# ASP.NET Core app**:
   ```powershell
   dotnet run
   ```
4. **Open your browser** and go to:
   ```
   http://127.0.0.1:5000
   ```

---

## Demonstration Login Accounts

You can also click **Fill Admin** or **Fill Institute** directly on the Login page (`/Auth/Login`):

- **Administrator (Demo):**
  - Email: `admin@sih1465-demo.edu.in`
  - Password: `Admin@123`
- **Institute (Demo):**
  - Email: `institute@sih1465-demo.edu.in`
  - Password: `Institute@123`
