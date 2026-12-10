using System.Globalization;
using System.Text;
using Sih1465Portal.Models;

namespace Sih1465Portal.Services;

public class PdfGeneratorService
{
    private const double PageW = 595.28;
    private const double PageH = 841.89;
    private const double MarginL = 42.0;
    private const double MarginR = 42.0;
    private const double MarginTop = 44.0;
    private const double MarginBottom = 48.0;
    private static double ContentW => PageW - MarginL - MarginR;

    private sealed class PdfCanvas
    {
        public readonly List<List<string>> Pages = new();
        public List<string> Current = new();
        public double Y = PageH - MarginTop;
        public string FooterTitle { get; init; } = "SIH1465 Curriculum Portal (Demo)";

        public PdfCanvas()
        {
            NewPage();
        }

        public void NewPage()
        {
            if (Current.Count > 0)
                Pages.Add(Current);
            Current = new List<string>();
            Y = PageH - MarginTop;
        }

        public bool EnsureSpace(double neededH)
        {
            if (Y - neededH < MarginBottom)
            {
                NewPage();
                return true;
            }
            return false;
        }

        public void RectFill(double x, double y, double w, double h, double r, double g, double b)
        {
            Current.Add(string.Create(CultureInfo.InvariantCulture,
                $"q {r:F3} {g:F3} {b:F3} rg {x:F2} {y:F2} {w:F2} {h:F2} re f Q"));
        }

        public void RectStroke(double x, double y, double w, double h, double r = 0.80, double g = 0.84, double b = 0.90, double lw = 0.6)
        {
            Current.Add(string.Create(CultureInfo.InvariantCulture,
                $"q {lw:F2} w {r:F3} {g:F3} {b:F3} RG {x:F2} {y:F2} {w:F2} {h:F2} re S Q"));
        }

        public void Text(double x, double y, string txt, double size = 10, bool bold = false, double r = 0.10, double g = 0.14, double b = 0.22)
        {
            var font = bold ? "F2" : "F1";
            var safe = SanitizePdfText(txt);
            Current.Add(string.Create(CultureInfo.InvariantCulture,
                $"BT /{font} {size:F1} Tf {r:F3} {g:F3} {b:F3} rg 1 0 0 1 {x:F2} {y:F2} Tm ({safe}) Tj ET"));
        }

        public byte[] BuildBytes()
        {
            if (Current.Count > 0)
            {
                Pages.Add(Current);
                Current = new List<string>();
            }

            var totalPages = Pages.Count;
            for (var i = 0; i < totalPages; i++)
            {
                var cmds = Pages[i];
                const double footerY = 24.0;
                cmds.Add(string.Create(CultureInfo.InvariantCulture,
                    $"q 0.6 w 0.84 0.88 0.94 RG {MarginL:F2} {footerY + 11:F2} m {PageW - MarginR:F2} {footerY + 11:F2} l S Q"));
                var leftTxt = SanitizePdfText(FooterTitle);
                var rightTxt = SanitizePdfText($"Page {i + 1} of {totalPages}");
                cmds.Add(string.Create(CultureInfo.InvariantCulture,
                    $"BT /F1 8.0 Tf 0.40 0.46 0.55 rg 1 0 0 1 {MarginL:F2} {footerY:F2} Tm ({leftTxt}) Tj ET"));
                cmds.Add(string.Create(CultureInfo.InvariantCulture,
                    $"BT /F1 8.0 Tf 0.40 0.46 0.55 rg 1 0 0 1 {PageW - MarginR - 55:F2} {footerY:F2} Tm ({rightTxt}) Tj ET"));
            }

            var latin1 = Encoding.GetEncoding("ISO-8859-1");
            var objects = new List<byte[]>
            {
                Encoding.ASCII.GetBytes("1 0 obj\n<< /Type /Catalog /Pages 2 0 R >>\nendobj\n"),
                Array.Empty<byte>(),
                Encoding.ASCII.GetBytes("3 0 obj\n<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>\nendobj\n"),
                Encoding.ASCII.GetBytes("4 0 obj\n<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica-Bold /Encoding /WinAnsiEncoding >>\nendobj\n"),
            };

            var pageObjIds = new List<int>();
            var nextId = 5;
            foreach (var cmds in Pages)
            {
                var pageId = nextId;
                var streamId = nextId + 1;
                nextId += 2;
                pageObjIds.Add(pageId);

                var streamData = latin1.GetBytes(string.Join('\n', cmds));
                var pageObj = Encoding.ASCII.GetBytes(string.Create(CultureInfo.InvariantCulture,
                    $"{pageId} 0 obj\n<< /Type /Page /Parent 2 0 R /MediaBox [0 0 {PageW:F2} {PageH:F2}] /Resources << /Font << /F1 3 0 R /F2 4 0 R >> >> /Contents {streamId} 0 R >>\nendobj\n"));

                using var streamMs = new MemoryStream();
                var header = Encoding.ASCII.GetBytes($"{streamId} 0 obj\n<< /Length {streamData.Length} >>\nstream\n");
                var footer = Encoding.ASCII.GetBytes("\nendstream\nendobj\n");
                streamMs.Write(header);
                streamMs.Write(streamData);
                streamMs.Write(footer);

                objects.Add(pageObj);
                objects.Add(streamMs.ToArray());
            }

            var kidsStr = string.Join(' ', pageObjIds.Select(pid => $"{pid} 0 R"));
            objects[1] = Encoding.ASCII.GetBytes($"2 0 obj\n<< /Type /Pages /Kids [{kidsStr}] /Count {pageObjIds.Count} >>\nendobj\n");

            using var ms = new MemoryStream();
            ms.Write(new byte[] { 0x25, 0x50, 0x44, 0x46, 0x2D, 0x31, 0x2E, 0x34, 0x0A, 0x25, 0xE2, 0xE3, 0xCF, 0xD3, 0x0A });
            var offsets = new List<long> { 0 };
            foreach (var obj in objects)
            {
                offsets.Add(ms.Position);
                ms.Write(obj);
            }

            var xrefPos = ms.Position;
            ms.Write(Encoding.ASCII.GetBytes($"xref\n0 {objects.Count + 1}\n0000000000 65535 f \n"));
            for (var i = 1; i < offsets.Count; i++)
            {
                ms.Write(Encoding.ASCII.GetBytes($"{offsets[i]:D10} 00000 n \n"));
            }

            ms.Write(Encoding.ASCII.GetBytes($"trailer\n<< /Size {objects.Count + 1} /Root 1 0 R >>\nstartxref\n{xrefPos}\n%%EOF\n"));
            return ms.ToArray();
        }
    }

    public byte[] GenerateCurriculumPdf(
        string title,
        string courseCode,
        string courseName,
        string branchCode,
        string branchName,
        string academicYear,
        string status,
        string? overviewOrNotes,
        IReadOnlyDictionary<int, List<SubjectItem>> subjectsBySemester,
        bool isInstituteCustom = false,
        string? instituteName = null,
        string? instituteCode = null,
        string? baseTitle = null)
    {
        var pdf = new PdfCanvas
        {
            FooterTitle = "SIH1465 Curriculum Portal | Prototype Demonstration Data (Not Official AICTE Release)"
        };

        var x0 = MarginL;
        var w = ContentW;

        // Top Banner
        const double bannerH = 68;
        pdf.RectFill(x0, pdf.Y - bannerH, w, bannerH, 0.059, 0.298, 0.506);
        pdf.Text(x0 + 16, pdf.Y - 22, "SIH1465 - UNIFIED MODEL CURRICULUM PORTAL", 9.0, true, 0.80, 0.90, 1.0);
        var titleLines = WrapLines(title, 66).Take(2).ToList();
        var ty = pdf.Y - 38;
        foreach (var line in titleLines)
        {
            pdf.Text(x0 + 16, ty, line, 13.0, true, 1.0, 1.0, 1.0);
            ty -= 15;
        }
        pdf.Y -= bannerH + 12;

        // Prototype Notice Strip
        const double noticeH = 20;
        pdf.RectFill(x0, pdf.Y - noticeH, w, noticeH, 0.937, 0.965, 1.0);
        pdf.RectStroke(x0, pdf.Y - noticeH, w, noticeH, 0.749, 0.859, 0.996);
        pdf.Text(x0 + 10, pdf.Y - 13.5, "PROTOTYPE NOTICE: Sample demonstration curriculum data generated by SIH1465 C# portal.", 8.2, true, 0.11, 0.31, 0.58);
        pdf.Y -= noticeH + 12;

        // Metadata Box
        var totalSubjects = subjectsBySemester.Values.Sum(v => v.Count);
        var totalCredits = subjectsBySemester.Values.SelectMany(v => v).Sum(s => s.Credits);

        var metaRows = new List<(string Label, string Val)>();
        if (isInstituteCustom)
            metaRows.Add(("Adopted By Institute", $"{instituteName} ({instituteCode})"));

        metaRows.Add(("Course / Program", $"{courseName} ({courseCode})"));
        metaRows.Add(("Branch / Discipline", $"{branchName} ({branchCode})"));
        metaRows.Add(("Academic Year", $"{academicYear}   |   Status: {status}"));
        metaRows.Add(("Total Semesters", $"{subjectsBySemester.Count}   |   Total Subjects: {totalSubjects}   |   Total Credits: {totalCredits:F1}"));

        if (isInstituteCustom && !string.IsNullOrWhiteSpace(baseTitle))
            metaRows.Add(("Base Model Reference", baseTitle));

        var boxH = 16 + metaRows.Count * 16;
        pdf.RectFill(x0, pdf.Y - boxH, w, boxH, 0.985, 0.990, 0.998);
        pdf.RectStroke(x0, pdf.Y - boxH, w, boxH, 0.82, 0.86, 0.92);
        var my = pdf.Y - 17;
        foreach (var (label, val) in metaRows)
        {
            pdf.Text(x0 + 12, my, $"{label}:", 8.8, true, 0.18, 0.25, 0.36);
            var clipped = val.Length > 76 ? val[..76] : val;
            pdf.Text(x0 + 145, my, clipped, 8.8, false, 0.10, 0.14, 0.22);
            my -= 16;
        }
        pdf.Y -= boxH + 14;

        if (!string.IsNullOrWhiteSpace(overviewOrNotes))
        {
            var noteLines = WrapLines(overviewOrNotes, 94);
            pdf.EnsureSpace(18 + noteLines.Count * 12);
            pdf.Text(x0, pdf.Y, "Curriculum Overview / Notes:", 9.5, true, 0.06, 0.30, 0.51);
            pdf.Y -= 13;
            foreach (var nl in noteLines)
            {
                pdf.Text(x0, pdf.Y, nl, 8.6, false, 0.22, 0.27, 0.34);
                pdf.Y -= 11.5;
            }
            pdf.Y -= 6;
        }

        double[] colX = [x0, x0 + 76, x0 + 308, x0 + 365, x0 + 432, x0 + 511];
        string[] headers = ["Code", "Subject Title", "Category", "L-T-P", "Credits"];
        const double rowH = 18;

        foreach (var sem in subjectsBySemester.Keys.OrderBy(k => k))
        {
            var semSubjects = subjectsBySemester[sem];
            var semCredits = semSubjects.Sum(s => s.Credits);

            pdf.EnsureSpace(68);
            pdf.RectFill(x0, pdf.Y - 20, w, 20, 0.11, 0.36, 0.62);
            pdf.Text(x0 + 10, pdf.Y - 13.5, $"SEMESTER {sem}", 9.5, true, 1.0, 1.0, 1.0);
            pdf.Text(x0 + w - 135, pdf.Y - 13.5, $"Subjects: {semSubjects.Count}  |  Credits: {semCredits:F1}", 8.5, true, 0.90, 0.95, 1.0);
            pdf.Y -= 20;

            DrawTableHeader(pdf, x0, w, rowH, colX, headers);

            for (var idx = 0; idx < semSubjects.Count; idx++)
            {
                if (pdf.EnsureSpace(22))
                    DrawTableHeader(pdf, x0, w, rowH, colX, headers);

                var subj = semSubjects[idx];
                if (idx % 2 == 1)
                    pdf.RectFill(x0, pdf.Y - rowH, w, rowH, 0.985, 0.990, 0.998);
                pdf.RectStroke(x0, pdf.Y - rowH, w, rowH, 0.86, 0.89, 0.94, 0.4);

                var titleStr = subj.SubjectName;
                if (isInstituteCustom && subj.IsCustomized)
                    titleStr += " [Customized]";
                if (titleStr.Length > 46)
                    titleStr = titleStr[..43] + "...";

                string[] vals =
                [
                    subj.SubjectCode.Length > 13 ? subj.SubjectCode[..13] : subj.SubjectCode,
                    titleStr,
                    subj.Category.Length > 10 ? subj.Category[..10] : subj.Category,
                    $"{subj.LectureHours}-{subj.TutorialHours}-{subj.PracticalHours}",
                    $"{subj.Credits:F1}"
                ];

                for (var c = 0; c < vals.Length; c++)
                    pdf.Text(colX[c] + 5, pdf.Y - 12.5, vals[c], 8.2, c == 0, 0.12, 0.16, 0.24);

                pdf.Y -= rowH;
            }
            pdf.Y -= 10;
        }

        // Detailed Syllabus & Course Outcomes
        pdf.NewPage();
        pdf.RectFill(x0, pdf.Y - 24, w, 24, 0.059, 0.298, 0.506);
        pdf.Text(x0 + 12, pdf.Y - 16, "DETAILED SYLLABUS & COURSE OUTCOMES", 10.5, true, 1.0, 1.0, 1.0);
        pdf.Y -= 34;

        foreach (var sem in subjectsBySemester.Keys.OrderBy(k => k))
        {
            foreach (var subj in subjectsBySemester[sem])
            {
                var sylLines = WrapLines(subj.Syllabus, 90);
                var coLines = WrapLines(subj.CourseOutcomes, 90);
                var needed = 38 + sylLines.Count * 11 + coLines.Count * 11 + 16;
                if (needed > (PageH - MarginTop - MarginBottom))
                    needed = 90;
                pdf.EnsureSpace(needed);

                pdf.RectFill(x0, pdf.Y - 20, w, 20, 0.92, 0.955, 1.0);
                pdf.RectStroke(x0, pdf.Y - 20, w, 20, 0.74, 0.84, 0.96);
                var tag = (isInstituteCustom && subj.IsCustomized) ? " [Customized]" : "";
                var headerTxt = $"Sem {sem} | {subj.SubjectCode} - {subj.SubjectName}{tag} ({subj.Category}, {subj.Credits:F1} Cr)";
                if (headerTxt.Length > 92) headerTxt = headerTxt[..92];
                pdf.Text(x0 + 8, pdf.Y - 13.5, headerTxt, 8.7, true, 0.06, 0.27, 0.49);
                pdf.Y -= 28;

                pdf.Text(x0 + 6, pdf.Y, "Syllabus Modules:", 8.4, true, 0.18, 0.24, 0.33);
                pdf.Y -= 12;
                foreach (var line in sylLines)
                {
                    pdf.EnsureSpace(14);
                    pdf.Text(x0 + 12, pdf.Y, line, 8.1, false, 0.20, 0.24, 0.30);
                    pdf.Y -= 11;
                }

                pdf.Y -= 3;
                pdf.EnsureSpace(20);
                pdf.Text(x0 + 6, pdf.Y, "Course Outcomes:", 8.4, true, 0.18, 0.24, 0.33);
                pdf.Y -= 12;
                foreach (var line in coLines)
                {
                    pdf.EnsureSpace(14);
                    pdf.Text(x0 + 12, pdf.Y, line, 8.1, false, 0.16, 0.28, 0.22);
                    pdf.Y -= 11;
                }
                pdf.Y -= 10;
            }
        }

        return pdf.BuildBytes();
    }

    private static void DrawTableHeader(PdfCanvas pdf, double x0, double w, double rowH, double[] colX, string[] headers)
    {
        pdf.RectFill(x0, pdf.Y - rowH, w, rowH, 0.92, 0.95, 0.99);
        pdf.RectStroke(x0, pdf.Y - rowH, w, rowH, 0.78, 0.84, 0.92);
        for (var i = 0; i < headers.Length; i++)
            pdf.Text(colX[i] + 5, pdf.Y - 12.5, headers[i], 8.2, true, 0.10, 0.22, 0.38);
        pdf.Y -= rowH;
    }

    private static List<string> WrapLines(string? text, int maxChars)
    {
        var result = new List<string>();
        if (string.IsNullOrEmpty(text))
            return result;

        foreach (var raw in text.Replace("\r", "").Split('\n'))
        {
            var trimmed = raw.Trim();
            if (trimmed.Length == 0)
            {
                result.Add("");
                continue;
            }
            var words = trimmed.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var line = new StringBuilder();
            foreach (var word in words)
            {
                if (line.Length == 0)
                {
                    line.Append(word);
                }
                else if (line.Length + 1 + word.Length <= maxChars)
                {
                    line.Append(' ').Append(word);
                }
                else
                {
                    result.Add(line.ToString());
                    line.Clear();
                    line.Append(word);
                }
            }
            if (line.Length > 0)
                result.Add(line.ToString());
        }
        return result;
    }

    private static string SanitizePdfText(string? text)
    {
        if (string.IsNullOrEmpty(text))
            return "";
        var clean = text
            .Replace("\u2013", "-")
            .Replace("\u2014", "--")
            .Replace("\u2018", "'")
            .Replace("\u2019", "'")
            .Replace("\u201c", "\"")
            .Replace("\u201d", "\"")
            .Replace("\u2022", "*")
            .Replace("\u00a0", " ")
            .Replace("\r", "");

        var latin1 = Encoding.GetEncoding("ISO-8859-1");
        clean = latin1.GetString(latin1.GetBytes(clean));
        return clean.Replace("\\", "\\\\").Replace("(", "\\(").Replace(")", "\\)");
    }
}
