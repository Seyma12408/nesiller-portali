using Microsoft.AspNetCore.Mvc;
using Nesiller.Models;
using Nesiller.Data;
using Nesiller.Services;
using System.Globalization;

namespace Nesiller.Controllers;

public class PortalController(ContentStore store, PortalDb db, CourseAccess access) : Controller
{
    [HttpGet("/")]
    public IActionResult Index() => View(store.FeaturedCourses.OrderBy(c => c.Id switch { "degerler" => 0, "akran" => 1, "kapsayici" => 2, _ => 3 }).Take(3).ToArray());

    [HttpGet("/egitimler")]
    public IActionResult Catalog(string? q, string? konu, string? hedef, string? sirala, string? duzey, string? bicim, string? sure)
    {
        ViewBag.Query = q;
        ViewBag.Topic = konu;
        ViewBag.Audience = hedef;
        ViewBag.Sort = sirala;
        ViewBag.Level = duzey;
        ViewBag.Format = bicim;
        ViewBag.Duration = sure;
        var courses = store.Courses.Where(c =>
            (string.IsNullOrEmpty(konu) || c.Topic == konu) &&
            (string.IsNullOrEmpty(hedef) || c.Audience == hedef) &&
            (string.IsNullOrEmpty(duzey) || c.Level == duzey) &&
            (string.IsNullOrEmpty(bicim) || c.Format == bicim) &&
            (sure switch { "kisa" => c.Duration <= 60, "uzun" => c.Duration > 60, _ => true }) &&
            Matches(q, c.Title, c.Topic, c.Summary, c.Audience));
        if (sirala == "ad") courses = courses.OrderBy(c => c.Title, StringComparer.Create(CultureInfo.GetCultureInfo("tr-TR"), true));
        return View(courses.ToArray());
    }

    [HttpGet("/egitimler/{id}")]
    public async Task<IActionResult> Detail(string id)
    {
        var course = store.Courses.SingleOrDefault(c => c.Id == id);
        if (course == null) return NotFound();
        ViewBag.CanStudy = await access.CanRead(course, User);
        if (course.RequiresEnrollment) Response.Headers.CacheControl = "no-store";
        return View(course);
    }

    [HttpGet("/egitimler/{id}/ders/{number:int}")]
    public async Task<IActionResult> Lesson(string id, int number)
    {
        var course = store.Courses.SingleOrDefault(c => c.Id == id);
        if (course == null || number < 1 || number > course.Lessons.Length) return NotFound();
        if (!await access.CanRead(course, User))
            return User.Identity?.IsAuthenticated == true ? RedirectToAction(nameof(Detail), new { id }) : Challenge();

        if (course.RequiresEnrollment) Response.Headers.CacheControl = "no-store";
        ViewBag.Number = number;
        if (User.Identity?.IsAuthenticated == true)
        {
            var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            ViewBag.Completed = db.Studies.Where(s => s.UserId == userId && s.CourseId == id && s.Complete).Select(s => s.Number).ToArray();
        }
        return View(course);
    }

    [HttpGet("/egitimler/{id}/ders/{number:int}/dosya/{type}")]
    public async Task<IActionResult> LessonFile(string id, int number, string type)
    {
        var course = store.Courses.SingleOrDefault(c => c.Id == id);
        if (course == null || !course.RequiresEnrollment || number < 1 || number > course.Lessons.Length) return NotFound();
        if (!await access.CanRead(course, User)) return StatusCode(403);
        var lesson = course.Lessons[number - 1];
        var (path, mime) = type switch
        {
            "video" => (lesson.Video, "video/mp4"),
            "pdf" => (lesson.Material, "application/pdf"),
            "altyazi" => (lesson.Captions, "text/vtt"),
            _ => (null, "")
        };
        if (path == null || access.Resolve(path) is not string file) return NotFound();
        Response.Headers.CacheControl = "private, no-store";
        return PhysicalFile(file, mime, enableRangeProcessing: true);
    }

    [HttpGet("/kaynaklar")]
    public IActionResult Resources(string? q, string? tur, string? proje, string? konu, string? gorunum, string? dil, string? hedef)
    {
        ViewBag.Query = q;
        ViewBag.Type = tur;
        ViewBag.Project = proje;
        ViewBag.Topic = konu;
        ViewBag.Language = dil;
        ViewBag.Audience = hedef;
        ViewBag.List = gorunum == "liste";
        var candidates = string.IsNullOrEmpty(proje) ? store.Resources : store.Outputs(proje);
        return View(candidates.Where(item =>
            (string.IsNullOrEmpty(tur) || item.Type == tur) &&
            (string.IsNullOrEmpty(konu) || store.Courses.Any(c => c.Id == item.CourseId && c.Topic == konu)) &&
            (string.IsNullOrEmpty(hedef) || store.Courses.Any(c => c.Id == item.CourseId && c.Audience == hedef)) &&
            (string.IsNullOrEmpty(dil) || dil == item.Language) &&
            Matches(q, item.Title, item.Summary, item.Author ?? "")).ToArray());
    }

    [HttpGet("/kaynaklar/{id}")]
    public IActionResult ResourceDetail(string id) =>
        store.Resources.SingleOrDefault(item => item.Id == id) is Resource resource ? View(resource) : NotFound();

    [HttpGet("/projeler")]
    public IActionResult Projects(string? durum)
    {
        ViewBag.Status = durum;
        return View(store.Projects.Where(p => string.IsNullOrEmpty(durum) || p.Status == durum).ToArray());
    }

    [HttpGet("/projeler/{id}")]
    public IActionResult ProjectDetail(string id, string? bolum, string? tur)
    {
        var project = store.Projects.SingleOrDefault(p => p.Id == id);
        if (project == null) return NotFound();
        ViewBag.OutputType = tur;
        ViewBag.Section = bolum is "faaliyetler" or "ciktilar" or "galeri" or "is-birlikleri" ? bolum : "genel";
        return View(project);
    }

    [HttpGet("/ara")]
    public IActionResult Search(string? q)
    {
        ViewBag.Query = q;
        ViewBag.Courses = store.Courses.Where(c => Matches(q, c.Title, c.Summary, c.Topic)).ToArray();
        ViewBag.Resources = store.Resources.Where(r => Matches(q, r.Title, r.Summary,
            store.Courses.SingleOrDefault(c => c.Id == r.CourseId)?.Topic ?? "")).ToArray();
        ViewBag.Projects = store.Projects.Where(p => Matches(q, p.Title, p.Summary) ||
            store.Outputs(p.Id).Any(r => Matches(q, store.Courses.SingleOrDefault(c => c.Id == r.CourseId)?.Topic ?? ""))).ToArray();
        ViewBag.Notices = store.Notices.Where(n => Matches(q, n.Title, n.Summary, n.Category)).ToArray();
        return View();
    }

    [HttpGet("/haberler/{id}")]
    public IActionResult NoticeDetail(string id) =>
        store.Notices.SingleOrDefault(n => n.Id == id) is Notice notice ? View(notice) : NotFound();

    [HttpGet("/icerik-kaynaklari")]
    public IActionResult Credits() => View();

    [HttpGet("/dernegimiz")]
    public IActionResult About() => View("Page", new PortalPage("Derneğimiz", "Eğitime katılımı ve toplumsal farkındalığı destekleyen çalışmalar.", "about"));

    [HttpGet("/gencler")]
    public IActionResult Youth() => View("Page", new PortalPage("Gençler ve Öğrenciler", "Öğren, katıl, deneyimini paylaş.", "youth"));

    [HttpGet("/haberler")]
    public IActionResult News() => View("Page", new PortalPage("Haberler ve Etkinlikler", "Dernekten haberler, yaklaşan etkinlikler ve atölye notları.", "news"));

    private static bool Matches(string? query, params string[] fields) =>
        string.IsNullOrWhiteSpace(query) || CultureInfo.GetCultureInfo("tr-TR").CompareInfo
            .IndexOf(string.Join(" ", fields), query.Trim(), CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0;
}
