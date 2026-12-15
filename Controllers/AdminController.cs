using System.Text.Json;
using System.Text;
using System.Security.Cryptography;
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

[Authorize(Roles = PanelAccess.Roles)]
[Route("yonetim")]
public partial class AdminController(PortalDb db, ContentStore store, UserManager<IdentityUser> users, SignInManager<IdentityUser> signIn) : Controller
{
    [HttpGet("")]
    public async Task<IActionResult> Dashboard()
    {
        var visibleKinds = ContentStore.Kinds.Where(CanEdit).ToArray();
        var canViewApplications = PanelAccess.Allows(User, "basvurular");
        var counts = await db.Content.AsNoTracking()
            .Where(x => ContentStore.Kinds.Contains(x.Kind) && x.State != "Arşivlendi" && visibleKinds.Contains(x.Kind))
            .GroupBy(x => new { x.Kind, x.State })
            .Select(group => new ContentCount(group.Key.Kind, group.Key.State, group.Count()))
            .ToArrayAsync();
        int? pending = !canViewApplications ? null : await db.Submissions.CountAsync(x => x.Status == "Alındı");
        var recent = !canViewApplications ? [] : await db.Submissions.AsNoTracking().OrderByDescending(x => x.Created)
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
    public async Task<IActionResult> Activity(string? kullanici, string? islem, DateOnly? baslangic, DateOnly? bitis)
    {
        if (!ModelState.IsValid || baslangic > bitis ||
            baslangic is { Year: < 2000 or > 9998 } || bitis is { Year: < 2000 or > 9998 })
            return BadRequest("Geçerli bir tarih aralığı seçin.");
        var query = db.AdminActivities.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(kullanici))
        {
            var actor = kullanici.Trim().ToLowerInvariant();
            query = query.Where(x => x.Actor.ToLower().Contains(actor));
        }
        if (!string.IsNullOrWhiteSpace(islem)) query = query.Where(x => x.Action == islem);
        if (baslangic is DateOnly start)
        {
            var from = start.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc).AddHours(-3);
            query = query.Where(x => x.Created >= from);
        }
        if (bitis is DateOnly end)
        {
            var until = end.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc).AddHours(-3);
            query = query.Where(x => x.Created < until);
        }
        ViewBag.Operations = await db.AdminActivities.Select(x => x.Action).Distinct().OrderBy(x => x).ToArrayAsync();
        return View(await query.OrderByDescending(x => x.Created).Take(100).ToArrayAsync());
    }

    [Authorize(Roles = "Admin,Editor,Staff")]
    [HttpPost("{kind}/arsiv")]
    public async Task<IActionResult> Archive(string kind, string id, bool restore)
    {
        if (!ContentStore.Kinds.Contains(kind)) return NotFound();
        if (!PanelAccess.Allows(User, kind, "archive")) return Forbid();
        var before = await db.Content.AsNoTracking().SingleOrDefaultAsync(x => x.Kind == kind && x.Id == id);
        if (before == null) return NotFound();
        if (restore != (before.State == "Arşivlendi")) return Conflict();
        await using var tx = await db.Database.BeginTransactionAsync();
        var affected = await db.Content.Where(x => x.Kind == kind && x.Id == id && x.State == before.State && x.Json == before.Json)
            .ExecuteUpdateAsync(set => set.SetProperty(x => x.State, restore ? "Taslak" : "Arşivlendi"));
        if (affected != 1) return Conflict();
        using var content = JsonDocument.Parse(before.Json);
        Record(restore ? "Arşivden çıkarıldı" : "İçerik arşivlendi", content.RootElement.GetProperty("Title").GetString() ?? id);
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        TempData["Message"] = restore ? "İçerik taslak olarak geri alındı." : "İçerik arşive taşındı.";
        return RedirectToAction(nameof(Index), new { kind, durum = restore ? "Taslak" : null });
    }

    [Authorize(Roles = "Admin,Editor,Staff")]
    [HttpGet("site")]
    public IActionResult Appearance() => PanelAccess.Allows(User, "site") ? View(store.Appearance) : Forbid();

    [Authorize(Roles = "Admin,Editor,Staff")]
    [HttpPost("site")]
    public async Task<IActionResult> Appearance(SiteAppearance form)
    {
        if (!PanelAccess.Allows(User, "site", "edit")) return Forbid();
        if (!string.IsNullOrWhiteSpace(form.Logo) && (!ValidMedia(form.Logo) ||
            !Regex.IsMatch(form.Logo.Split('?', '#')[0], @"\.(png|jpg|jpeg|webp)$", RegexOptions.IgnoreCase)))
            ModelState.AddModelError(nameof(form.Logo), "Logo için geçerli bir PNG, JPEG veya WebP bağlantısı girin.");
        if (!ModelState.IsValid) return View(form);
        await using var tx = await db.Database.BeginTransactionAsync();
        var previous = store.Appearance;
        var json = JsonSerializer.Serialize(form);
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "Content" ("Kind","Id","Json","State","Featured")
            VALUES ('site','appearance',{json},'Yayımlandı',false)
            ON CONFLICT ("Kind","Id") DO UPDATE SET "Json"=EXCLUDED."Json"
            """);

        var fields = new List<string>();
        if (previous.Logo != form.Logo) fields.Add("Site logosu");
        if (previous.Brand != form.Brand) fields.Add("Site adı");
        if (previous.HeroTitle != form.HeroTitle) fields.Add("Ana başlık");
        if (previous.HeroSubtitle != form.HeroSubtitle) fields.Add("Alt başlık");
        if (previous.Footer != form.Footer) fields.Add("Alt bilgi");
        if (previous.ShowTopics != form.ShowTopics || previous.ShowCourses != form.ShowCourses ||
            previous.ShowResources != form.ShowResources || previous.ShowProjects != form.ShowProjects ||
            previous.ShowYouth != form.ShowYouth || previous.ShowNews != form.ShowNews) fields.Add("Ana sayfa bölümleri");
        if (fields.Count > 0) Record("Site görünümü güncellendi", string.Join(", ", fields));
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        TempData["Message"] = "Site görünümü kaydedildi.";
        return RedirectToAction(nameof(Appearance));
    }

    private AdminListItem[] FindItems(IEnumerable<string> kinds, string? q, string? state)
    {
        var query = q?.Trim();
        var comparison = CultureInfo.GetCultureInfo("tr-TR").CompareInfo;
        return kinds.SelectMany(store.Entries)
            .Where(x => string.IsNullOrEmpty(state) ? x.State != "Arşivlendi" : x.State == state)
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
        if (!PanelAccess.Allows(User, kind, "edit")) return Forbid();
        ViewBag.Kind = kind;
        ViewBag.Id = id;
        if (id is null) return View(new EditContent());
        var entry = store.Entries(kind).SingleOrDefault(x => x.Id == id);
        if (entry is null) return NotFound();
        if (entry.State == "Arşivlendi") return Conflict("Düzenlemeden önce içeriği arşivden çıkarın.");
        if (!PanelAccess.Allows(User, kind, "publish") && entry.State == "Yayımlandı") return Forbid();
        var form = kind switch
        {
            "egitim" => Read(JsonSerializer.Deserialize<Course>(entry.Json)!),
            "kaynak" => Read(JsonSerializer.Deserialize<Resource>(entry.Json)!),
            "proje" => Read(JsonSerializer.Deserialize<Project>(entry.Json)!),
            _ => Read(JsonSerializer.Deserialize<Notice>(entry.Json)!)
        };
        form.State = entry.State;
        form.Featured = entry.Featured;
        form.Revision = Revision(entry);
        return View(form);
    }

    [HttpPost("{kind}/duzenle/{id?}")]
    public async Task<IActionResult> Edit(string kind, string? id, EditContent form)
    {
        if (!ContentStore.Kinds.Contains(kind)) return NotFound();
        if (!PanelAccess.Allows(User, kind, "edit")) return Forbid();
        var entry = id is null ? null : await db.Content.FindAsync(kind, id);
        if (id is not null && entry is null) return NotFound();
        if (entry?.State == "Arşivlendi") return Conflict("Düzenlemeden önce içeriği arşivden çıkarın.");
        if (entry != null && form.Revision != null && form.Revision != Revision(entry))
            return Conflict("Bu içerik başka bir işlemle değişti. Listeye dönüp güncel sürümü açın.");
        if (!ContentStore.States.Contains(form.State)) return BadRequest();
        if (!PanelAccess.Allows(User, kind, "publish") && (form.State == "Yayımlandı" || entry?.State == "Yayımlandı")) return Forbid();

        var lessons = form.Lessons.Where(x => !string.IsNullOrWhiteSpace(x.Title)).ToArray();
        if (kind == "egitim" && entry != null && form.Revision != null)
        {
            var existing = JsonSerializer.Deserialize<Course>(entry.Json)!;
            var progress = await db.Studies.Where(x => x.CourseId == existing.Id).Select(x => x.Number).Distinct().ToArrayAsync();
            if (progress.Any(number => number <= existing.Lessons.Length &&
                (number > lessons.Length || lessons[number - 1].OriginalNumber != number)))
                ModelState.AddModelError("", "Öğrenci ilerlemesi bulunan derslerin sırası değiştirilemez ve dersler kaldırılamaz.");
        }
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

        var key = entry?.Id ?? Guid.NewGuid().ToString("N");
        object value = kind switch
        {
            "egitim" => new Course(key, form.Title, form.Category!, form.Summary,
                lessons.Select(l => new Lesson(l.Title!, l.Prompt ?? "", l.Video, l.Material, l.Module, l.Captions, l.Transcript)).ToArray(),
                form.Audience!, form.Image, form.Level ?? "Başlangıç", form.Format ?? "Video eğitim", form.Duration, form.Author, form.Extra, form.RequiresEnrollment),
            "kaynak" => new Resource(key, form.Title, form.Category!, form.CourseId ?? "", form.Summary, form.ProjectId, form.File, form.Image, form.Format ?? "Türkçe", form.Author, form.Extra),
            "proje" => new Project(key, form.Title, form.Summary, form.Image ?? "/media/proje.webp", form.Category!, form.Extra, form.Partners, gallery),
            _ => new Notice(key, form.Title, form.Summary, form.Category!, form.Image, form.Date, form.Deadline)
        };
        var json = JsonSerializer.Serialize(value);
        var featured = PanelAccess.Allows(User, kind, "publish") && form.Featured;
        await using var transaction = await db.Database.BeginTransactionAsync();
        if (entry == null)
        {
            db.Content.Add(new ContentEntry { Kind = kind, Id = key, Json = json, State = form.State, Featured = featured });
        }
        else
        {
            var updated = await db.Content.Where(x => x.Kind == kind && x.Id == key && x.Json == entry.Json &&
                x.State == entry.State && x.Featured == entry.Featured)
                .ExecuteUpdateAsync(set => set.SetProperty(x => x.Json, json).SetProperty(x => x.State, form.State)
                    .SetProperty(x => x.Featured, featured));
            if (updated != 1) return Conflict("Bu içerik başka bir işlemle değişti.");
        }
        Record(entry == null ? "İçerik eklendi" : "İçerik güncellendi", $"{form.Title} · {form.State}");
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        TempData["Message"] = "İçerik kaydedildi.";
        return RedirectToAction(nameof(Index), new { kind });
    }

    [Authorize(Roles = "Admin,Editor,Staff")]
    [HttpGet("basvurular")]
    public async Task<IActionResult> Submissions(string? durum)
    {
        if (!PanelAccess.Allows(User, "basvurular")) return Forbid();
        ViewBag.Students = await users.Users.ToDictionaryAsync(u => u.Id, u => u.Email);
        ViewBag.State = durum;
        return View(await db.Submissions.AsNoTracking()
            .Where(x => string.IsNullOrEmpty(durum) || x.Status == durum)
            .OrderByDescending(x => x.Created).ToArrayAsync());
    }

    [Authorize(Roles = "Admin,Editor,Staff")]
    [HttpPost("basvurular")]
    public async Task<IActionResult> SubmissionStatus(string userId, string opportunity, string status)
    {
        if (!PanelAccess.Allows(User, "basvurular", "edit")) return Forbid();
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
    public async Task<IActionResult> Users(string? q)
    {
        ViewBag.Query = q;
        var search = q?.Trim().ToUpperInvariant();
        return View(await users.Users.Where(x => string.IsNullOrEmpty(search) || (x.NormalizedEmail != null && x.NormalizedEmail.Contains(search)))
            .OrderBy(u => u.Email).ToArrayAsync());
    }

    [Authorize(Roles = "Admin")]
    [HttpGet("kullanicilar/yeni")]
    public IActionResult CreateUser() => View(new StaffAccount());

    [Authorize(Roles = "Admin")]
    [HttpPost("kullanicilar/yeni")]
    public async Task<IActionResult> CreateUser(StaffAccount form)
    {
        if (form.Role is not ("Student" or "Editor" or "Instructor" or "Admin" or "Staff")) return BadRequest();
        if (!ModelState.IsValid) return View(form);
        await using var tx = await db.Database.BeginTransactionAsync();
        var user = new IdentityUser { Email = form.Email.Trim(), UserName = form.Email.Trim(), LockoutEnabled = true };
        var created = await users.CreateAsync(user, form.Password);
        if (!created.Succeeded)
        {
            foreach (var error in created.Errors)
                ModelState.AddModelError("", error.Code.StartsWith("Duplicate", StringComparison.Ordinal)
                    ? "Bu e-posta adresi zaten kayıtlı." : "En az 12 karakterli, büyük harf, küçük harf ve rakam içeren parola kullanın.");
            return View(form);
        }
        if (form.Role != "Student" && !(await users.AddToRoleAsync(user, form.Role)).Succeeded) return BadRequest();
        Record("Kullanıcı oluşturuldu", user.Email + " · " + form.Role);
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        TempData["Message"] = "Kullanıcı hesabı oluşturuldu.";
        return RedirectToAction(nameof(Users));
    }

    [Authorize(Roles = "Admin")]
    [HttpPost("kullanicilar/durum")]
    public async Task<IActionResult> SetUserStatus(string id, bool suspend)
    {
        var user = await users.FindByIdAsync(id);
        if (user == null) return NotFound();
        if (user.Id == users.GetUserId(User) || await users.IsInRoleAsync(user, "Admin")) return Forbid();
        await using var tx = await db.Database.BeginTransactionAsync();
        if (!(await users.SetLockoutEnabledAsync(user, true)).Succeeded ||
            !(await users.SetLockoutEndDateAsync(user, suspend ? DateTimeOffset.MaxValue : null)).Succeeded ||
            (!suspend && !(await users.ResetAccessFailedCountAsync(user)).Succeeded) ||
            !(await users.UpdateSecurityStampAsync(user)).Succeeded) return Conflict();
        Record(suspend ? "Hesap askıya alındı" : "Hesap yeniden açıldı", user.Email ?? user.Id);
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        TempData["Message"] = suspend ? "Hesap askıya alındı." : "Hesap yeniden açıldı.";
        return RedirectToAction(nameof(Users));
    }

    [Authorize(Roles = "Admin")]
    [HttpPost("kullanicilar")]
    public async Task<IActionResult> SetRole(string id, string role)
    {
        if (role is not ("Student" or "Editor" or "Instructor" or "Admin" or "Staff")) return BadRequest();
        var user = await users.FindByIdAsync(id);
        if (user == null) return NotFound();
        var previous = await users.GetRolesAsync(user);
        if (previous.Contains("Admin")) return Forbid();
        await using var transaction = await db.Database.BeginTransactionAsync();
        var claims = (await users.GetClaimsAsync(user)).Where(x => x.Type == PanelAccess.ClaimType).ToArray();
        if (role != PanelAccess.Staff && claims.Length > 0 &&
            !(await users.RemoveClaimsAsync(user, claims)).Succeeded) return Conflict();
        var removed = await users.RemoveFromRolesAsync(user, previous);
        if (!removed.Succeeded) return BadRequest();
        if (role != "Student" && !(await users.AddToRoleAsync(user, role)).Succeeded) return BadRequest();
        if (!(await users.UpdateSecurityStampAsync(user)).Succeeded) return BadRequest();
        Record("Kullanıcı rolü güncellendi", $"{user.Email} · {role}");
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return RedirectToAction(nameof(Users));
    }

    private static string Revision(ContentEntry entry) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{entry.State}|{entry.Featured}|{entry.Json}")));

    private bool CanEdit(string kind) => PanelAccess.Allows(User, kind);
    private static bool ValidMedia(string? value) => string.IsNullOrWhiteSpace(value) ||
        Regex.IsMatch(value, @"^/media/(?:egitim/)?[a-zA-Z0-9._-]+\.(pdf|mp4|vtt|webp|jpg|jpeg|png)$", RegexOptions.IgnoreCase) ||
        (Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.Scheme == "https" && uri.UserInfo.Length == 0);
    private static EditContent Read(Course c) => new()
    {
        Title = c.Title, Summary = c.Summary, Category = c.Topic, Audience = c.Audience, Image = c.Cover, RequiresEnrollment = c.RequiresEnrollment, Level = c.Level, Format = c.Format, Duration = c.Duration, Author = c.Instructor, Extra = c.Outcomes,
        Lessons = c.Lessons.Select((l, index) => new LessonInput
        {
            OriginalNumber = index + 1, Title = l.Title, Prompt = l.Prompt, Video = l.Video, Material = l.Material, Module = l.Module, Captions = l.Captions, Transcript = l.Transcript
        }).ToArray()
    };
    private static EditContent Read(Resource r) => new() { Title = r.Title, Summary = r.Summary, Category = r.Type, CourseId = r.CourseId, ProjectId = r.ProjectId, File = r.File, Image = r.Cover, Format = r.Language, Author = r.Author, Extra = r.Usage };
    private static EditContent Read(Project p) => new() { Title = p.Title, Summary = p.Summary, Category = p.Status, Image = p.ImageUrl, Extra = p.Activities, Partners = p.Partners, Gallery = string.Join('\n', p.Gallery ?? []) };
    private static EditContent Read(Notice n) => new() { Title = n.Title, Summary = n.Summary, Category = n.Category, Image = n.Image, Date = n.Date, Deadline = n.Deadline };
}
