using System.Text.Json;
using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Nesiller.Data;
using Nesiller.Models;
using Nesiller.Services;

namespace Nesiller.Controllers;

[Authorize(Roles = "Admin,Editor,Instructor")]
[Route("yonetim")]
public class AdminController(PortalDb db, ContentStore store, UserManager<IdentityUser> users) : Controller
{
    [HttpGet("")]
    public async Task<IActionResult> Dashboard()
    {
        var counts = await db.Content.AsNoTracking()
            .Where(x => !IsInstructor || x.Kind == "egitim" || x.Kind == "kaynak")
            .GroupBy(x => new { x.Kind, x.State })
            .Select(group => new ContentCount(group.Key.Kind, group.Key.State, group.Count()))
            .ToArrayAsync();
        int? pending = IsInstructor ? null : await db.Submissions.CountAsync(x => x.Status == "Alındı");
        var recent = IsInstructor ? [] : await db.Submissions.AsNoTracking().OrderByDescending(x => x.Created)
            .Take(5).Select(x => new AdminSubmissionRow(x.Opportunity, x.Status, x.Created)).ToArrayAsync();
        return View(new AdminDashboard(counts, pending, recent));
    }

    [HttpGet("{kind:regex(^(egitim|kaynak|proje|duyuru)$)}")]
    public IActionResult Index(string kind, string? q, string? durum)
    {
        if (!CanEdit(kind)) return Forbid();
        ViewBag.Kind = kind;
        ViewBag.Query = q;
        ViewBag.State = durum;
        return View(FindItems([kind], q, durum));
    }

    [HttpGet("ara")]
    public IActionResult Search(string? q)
    {
        ViewBag.Query = q;
        return View(string.IsNullOrWhiteSpace(q) ? [] : FindItems(ContentStore.Kinds.Where(CanEdit), q, null));
    }

    [Authorize(Roles = "Admin")]
    [HttpGet("aktivite")]
    public async Task<IActionResult> Activity() =>
        View(await db.AdminActivities.AsNoTracking().OrderByDescending(x => x.Created).Take(100).ToArrayAsync());

    private AdminListItem[] FindItems(IEnumerable<string> kinds, string? q, string? state)
    {
        var query = q?.Trim();
        var comparison = CultureInfo.GetCultureInfo("tr-TR").CompareInfo;
        return kinds.SelectMany(store.Entries)
            .Where(x => string.IsNullOrEmpty(state) || x.State == state)
            .Select(x =>
            {
                using var data = JsonDocument.Parse(x.Json);
                return new AdminListItem(x.Kind, x.Id, data.RootElement.GetProperty("Title").GetString()!, x.State, x.Featured);
            })
            .Where(x => string.IsNullOrEmpty(query) || comparison.IndexOf(x.Title, query, CompareOptions.IgnoreCase) >= 0)
            .ToArray();
    }

    private void Record(string action, string target) =>
        db.AdminActivities.Add(new AdminActivity { Actor = User.Identity?.Name ?? "", Action = action, Target = target });

    [HttpGet("{kind}/duzenle/{id?}")]
    public IActionResult Edit(string kind, string? id)
    {
        if (!ContentStore.Kinds.Contains(kind)) return NotFound();
        if (!CanEdit(kind)) return Forbid();
        ViewBag.Kind = kind;
        ViewBag.Id = id;
        if (id is null) return View(new EditContent());
        var entry = store.Entries(kind).SingleOrDefault(x => x.Id == id);
        if (entry is null) return NotFound();
        if (IsInstructor && entry.State == "Yayımlandı") return Forbid();
        var form = kind switch
        {
            "egitim" => Read(JsonSerializer.Deserialize<Course>(entry.Json)!),
            "kaynak" => Read(JsonSerializer.Deserialize<Resource>(entry.Json)!),
            "proje" => Read(JsonSerializer.Deserialize<Project>(entry.Json)!),
            _ => Read(JsonSerializer.Deserialize<Notice>(entry.Json)!)
        };
        form.State = entry.State;
        form.Featured = entry.Featured;
        return View(form);
    }

    [HttpPost("{kind}/duzenle/{id?}")]
    public async Task<IActionResult> Edit(string kind, string? id, EditContent form)
    {
        if (!ContentStore.Kinds.Contains(kind)) return NotFound();
        if (!CanEdit(kind)) return Forbid();
        var entry = id is null ? null : await db.Content.FindAsync(kind, id);
        if (id is not null && entry is null) return NotFound();
        if (!ContentStore.States.Contains(form.State)) return BadRequest();
        if (IsInstructor && (form.State == "Yayımlandı" || entry?.State == "Yayımlandı")) return Forbid();

        var lessons = form.Lessons.Where(x => !string.IsNullOrWhiteSpace(x.Title)).ToArray();
        var gallery = (form.Gallery ?? "").Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var links = new[] { form.Image, form.File }.Concat(gallery)
            .Concat(lessons.SelectMany(x => new[] { x.Video, x.Material, x.Captions }));
        if (kind == "egitim")
        {
            if (form.RequiresEnrollment && lessons.Any(lesson =>
                !CourseAccess.MatchesPrivateExtension(lesson.Video, ".mp4") ||
                (!string.IsNullOrWhiteSpace(lesson.Material) && !CourseAccess.MatchesPrivateExtension(lesson.Material, ".pdf")) ||
                (!string.IsNullOrWhiteSpace(lesson.Captions) && !CourseAccess.MatchesPrivateExtension(lesson.Captions, ".vtt"))))
                ModelState.AddModelError("", "Kayıt gerektiren eğitimlerde MP4, PDF ve VTT bağlantılarını Medya ekranının özel yükleme seçeneğiyle oluşturun.");
            if (!form.RequiresEnrollment && lessons.Any(lesson =>
                CourseAccess.IsPrivate(lesson.Video) || CourseAccess.IsPrivate(lesson.Material) || CourseAccess.IsPrivate(lesson.Captions)))
                ModelState.AddModelError("", "Özel ders dosyaları yalnızca kayıt gerektiren eğitimlerde kullanılabilir.");
        }

        if (links.Any(link => !ValidMedia(link) && !CourseAccess.ValidPrivatePath(link)) ||
            CourseAccess.IsPrivate(form.Image) || CourseAccess.IsPrivate(form.File) || gallery.Any(CourseAccess.IsPrivate)) ModelState.AddModelError("", "Geçerli bir HTTPS veya portal medya bağlantısı girin.");
        if (kind == "egitim" && (lessons.Length == 0 || string.IsNullOrWhiteSpace(form.Category) || string.IsNullOrWhiteSpace(form.Audience)))
            ModelState.AddModelError("", "Konu, hedef kitle ve en az bir ders başlığı gerekli.");
        if (kind == "kaynak" && (string.IsNullOrWhiteSpace(form.Category) ||
            (!string.IsNullOrEmpty(form.CourseId) && !store.Entries("egitim").Any(x => x.Id == form.CourseId)) ||
            (!string.IsNullOrEmpty(form.ProjectId) && !store.Entries("proje").Any(x => x.Id == form.ProjectId))))
            ModelState.AddModelError("", "Kaynak türünü ve varsa geçerli eğitim ve proje ilişkilerini seçin.");
        if (kind == "kaynak" && form.State == "Yayımlandı" && form.File == null &&
            !PortalContent.Resources.Any(x => x.Id == id && x.CourseId == form.CourseId))
            ModelState.AddModelError("", "Yayımlanacak kaynak için dosya bağlantısı gerekli.");
        if (kind == "proje" && form.Category is not ("Devam Eden" or "Tamamlanan" or "Örnek proje"))
            ModelState.AddModelError("", "Bir proje durumu seçin.");
        if (kind == "duyuru" && form.Category is not ("Haber" or "Etkinlik" or "Gönüllülük" or "Deneyim"))
            ModelState.AddModelError("", "Bir duyuru türü seçin.");
        if (!ModelState.IsValid)
        {
            ViewBag.Kind = kind;
            ViewBag.Id = id;
            return View(form);
        }

        if (entry == null)
        {
            id = Guid.NewGuid().ToString("N");
            entry = new ContentEntry { Kind = kind, Id = id };
            db.Content.Add(entry);
        }
        var key = entry.Id;
        object value = kind switch
        {
            "egitim" => new Course(key, form.Title, form.Category!, form.Summary,
                lessons.Select(l => new Lesson(l.Title!, l.Prompt ?? "", l.Video, l.Material, l.Module, l.Captions, l.Transcript)).ToArray(),
                form.Audience!, form.Image, form.Level ?? "Başlangıç", form.Format ?? "Video eğitim", form.Duration, form.Author, form.Extra, form.RequiresEnrollment),
            "kaynak" => new Resource(key, form.Title, form.Category!, form.CourseId ?? "", form.Summary, form.ProjectId, form.File, form.Image, form.Format ?? "Türkçe", form.Author, form.Extra),
            "proje" => new Project(key, form.Title, form.Summary, form.Image ?? "/media/proje.webp", form.Category!, form.Extra, form.Partners, gallery),
            _ => new Notice(key, form.Title, form.Summary, form.Category!, form.Image, form.Date, form.Deadline)
        };
        Record(db.Entry(entry).State == EntityState.Added ? "İçerik eklendi" : "İçerik güncellendi",
            $"{form.Title} · {form.State}");
        entry.Json = JsonSerializer.Serialize(value);
        entry.State = form.State;
        entry.Featured = !IsInstructor && form.Featured;
        await db.SaveChangesAsync();
        TempData["Message"] = "İçerik kaydedildi.";
        return RedirectToAction(nameof(Index), new { kind });
    }

    [Authorize(Roles = "Admin,Editor")]
    [HttpGet("basvurular")]
    public async Task<IActionResult> Submissions(string? durum)
    {
        ViewBag.Students = await users.Users.ToDictionaryAsync(u => u.Id, u => u.Email);
        ViewBag.State = durum;
        return View(await db.Submissions.AsNoTracking()
            .Where(x => string.IsNullOrEmpty(durum) || x.Status == durum)
            .OrderByDescending(x => x.Created).ToArrayAsync());
    }

    [Authorize(Roles = "Admin,Editor")]
    [HttpPost("basvurular")]
    public async Task<IActionResult> SubmissionStatus(string userId, string opportunity, string status)
    {
        if (!ContentStore.SubmissionStates.Contains(status)) return BadRequest();
        var item = await db.Submissions.FindAsync(userId, opportunity);
        if (item == null) return NotFound();
        if (item.Status == status) return RedirectToAction(nameof(Submissions));
        Record("Başvuru durumu değişti", $"{item.Status} → {status}");
        item.Status = status;
        await db.SaveChangesAsync();
        return RedirectToAction(nameof(Submissions));
    }

    [Authorize(Roles = "Admin")]
    [HttpGet("kullanicilar")]
    public async Task<IActionResult> Users() => View(await users.Users.OrderBy(u => u.Email).ToArrayAsync());

    [Authorize(Roles = "Admin")]
    [HttpPost("kullanicilar")]
    public async Task<IActionResult> SetRole(string id, string role)
    {
        if (role is not ("Student" or "Editor" or "Instructor")) return BadRequest();
        var user = await users.FindByIdAsync(id);
        if (user == null) return NotFound();
        var previous = await users.GetRolesAsync(user);
        if (previous.Contains("Admin")) return Forbid();
        await using var transaction = await db.Database.BeginTransactionAsync();
        var removed = await users.RemoveFromRolesAsync(user, previous);
        if (!removed.Succeeded) return BadRequest();
        if (role != "Student" && !(await users.AddToRoleAsync(user, role)).Succeeded) return BadRequest();
        if (!(await users.UpdateSecurityStampAsync(user)).Succeeded) return BadRequest();
        Record("Kullanıcı rolü güncellendi", $"{user.Email} · {role}");
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return RedirectToAction(nameof(Users));
    }

    [Authorize(Roles = "Admin,Editor")]
    [HttpGet("mesajlar")]
    public async Task<IActionResult> Messages() =>
        View(await db.ContactMessages.AsNoTracking().OrderByDescending(m => m.Received).Take(100).ToArrayAsync());

    private bool IsInstructor => User.IsInRole("Instructor") && !User.IsInRole("Admin") && !User.IsInRole("Editor");
    private bool CanEdit(string kind) => !IsInstructor || kind is "egitim" or "kaynak";
    private static bool ValidMedia(string? value) => string.IsNullOrWhiteSpace(value) ||
        Regex.IsMatch(value, @"^/media/(?:egitim/)?[a-zA-Z0-9._-]+\.(pdf|mp4|vtt|webp|jpg|jpeg|png)$", RegexOptions.IgnoreCase) ||
        (Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.Scheme == "https" && uri.UserInfo.Length == 0);
    private static EditContent Read(Course c) => new()
    {
        Title = c.Title, Summary = c.Summary, Category = c.Topic, Audience = c.Audience, Image = c.Cover, RequiresEnrollment = c.RequiresEnrollment, Level = c.Level, Format = c.Format, Duration = c.Duration, Author = c.Instructor, Extra = c.Outcomes,
        Lessons = c.Lessons.Select(l => new LessonInput
        {
            Title = l.Title, Prompt = l.Prompt, Video = l.Video, Material = l.Material, Module = l.Module, Captions = l.Captions, Transcript = l.Transcript
        }).ToArray()
    };
    private static EditContent Read(Resource r) => new() { Title = r.Title, Summary = r.Summary, Category = r.Type, CourseId = r.CourseId, ProjectId = r.ProjectId, File = r.File, Image = r.Cover, Format = r.Language, Author = r.Author, Extra = r.Usage };
    private static EditContent Read(Project p) => new() { Title = p.Title, Summary = p.Summary, Category = p.Status, Image = p.ImageUrl, Extra = p.Activities, Partners = p.Partners, Gallery = string.Join('\n', p.Gallery ?? []) };
    private static EditContent Read(Notice n) => new() { Title = n.Title, Summary = n.Summary, Category = n.Category, Image = n.Image, Date = n.Date, Deadline = n.Deadline };
}
