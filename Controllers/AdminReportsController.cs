using System.Globalization;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Nesiller.Data;
using Nesiller.Models;

namespace Nesiller.Controllers;

[Authorize(Roles = "Admin,Staff")]
[Route("yonetim/raporlar")]
public sealed class AdminReportsController(PortalDb db, ContentStore store) : Controller
{
    [HttpGet("")]
    public async Task<IActionResult> Index(DateOnly? baslangic, DateOnly? bitis, string? egitim, string? bicim, CancellationToken cancellation)
    {
        if (!PanelAccess.Allows(User, "raporlar", bicim == "csv" ? "export" : "view")) return Forbid();
        var today = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(3));
        var start = baslangic ?? today.AddDays(-29);
        var end = bitis ?? today;
        if (!ModelState.IsValid || start < new DateOnly(2000, 1, 1) || end > today ||
            end < start || end.DayNumber - start.DayNumber > 365)
            return BadRequest("En fazla 366 günlük bir tarih aralığı seçin.");

        var fromUtc = start.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc).AddHours(-3);
        var untilUtc = end.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc).AddHours(-3);
        var courses = store.Courses.OrderBy(x => x.Title).ToArray();
        if (!string.IsNullOrEmpty(egitim) && !courses.Any(x => x.Id == egitim))
            return NotFound();

        var selected = courses.Where(x => string.IsNullOrEmpty(egitim) || x.Id == egitim).ToArray();
        var ids = selected.Select(x => x.Id).ToArray();
        var enrollments = db.Enrollments.AsNoTracking().Where(x =>
            ids.Contains(x.CourseId) && x.Created >= fromUtc && x.Created < untilUtc);
        var totals = await enrollments.GroupBy(x => x.CourseId)
            .Select(x => new { Id = x.Key, Count = x.Count() }).ToDictionaryAsync(x => x.Id, x => x.Count, cancellation);
        var summaries = new List<CourseParticipation>();
        foreach (var course in selected)
        {
            var count = totals.GetValueOrDefault(course.Id);
            var completed = 0;
            if (count > 0 && course.Lessons.Length > 0)
            {
                var lessonCount = course.Lessons.Length;
                completed = await enrollments.Where(x => x.CourseId == course.Id)
                    .CountAsync(e => db.Studies.Count(s => s.UserId == e.UserId && s.CourseId == e.CourseId &&
                        s.Complete && s.Number >= 1 && s.Number <= lessonCount) == lessonCount, cancellation);
            }
            summaries.Add(new CourseParticipation(course.Title, count, completed));
        }

        if (bicim == "csv")
        {
            var lines = summaries.Select(row => string.Join(";", CsvCell(row.Title),
                row.Enrolled.ToString(CultureInfo.InvariantCulture), (row.Enrolled - row.Completed).ToString(CultureInfo.InvariantCulture), row.Completed.ToString(CultureInfo.InvariantCulture)));
            var csv = "\uFEFFEğitim;Kayıt;Devam eden;Tamamlayan\r\n" + string.Join("\r\n", lines);
            return File(Encoding.UTF8.GetBytes(csv), "text/csv; charset=utf-8", "egitim-katilim.csv");
        }

        return View(new ParticipationReport(start, end, egitim, courses, summaries));
    }

    private static string CsvCell(string value)
    {
        var trimmed = value.TrimStart();
        if (trimmed.Length > 0 && "=+-@".Contains(trimmed[0]))
            value = "'" + value;
        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }
}
