using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Nesiller.Data;
using Nesiller.Models;
using Nesiller.Services;

namespace Nesiller.Controllers;

public class AccountController(UserManager<IdentityUser> users, SignInManager<IdentityUser> signIn, PortalDb db, ContentStore store, CourseAccess access, AccountMail mail) : Controller
{
    [HttpGet("/yonetim/giris")]
    public IActionResult ManagementLogin() => PanelAccess.Allows(User, "panel") ? Redirect("/yonetim") : Login("/yonetim");

    [HttpGet("/giris")]
    public IActionResult Login(string? returnUrl)
    {
        ViewBag.Management = IsManagementTarget(returnUrl);
        return View("Credentials", new Credentials { ReturnUrl = returnUrl });
    }

    [HttpPost("/giris")]
    public async Task<IActionResult> Login(Credentials form)
    {
        ViewBag.Management = IsManagementTarget(form.ReturnUrl);
        if (ModelState.IsValid)
        {
            var result = await signIn.PasswordSignInAsync(form.Email.Trim(), form.Password, false, lockoutOnFailure: true);
            if (result.Succeeded)
            {
                var account = await users.FindByNameAsync(form.Email.Trim());
                var staff = account != null && PanelAccess.Allows(await signIn.CreateUserPrincipalAsync(account), "panel");
                if (ViewBag.Management is true && !staff)
                    return Redirect("/panelim");
                if (Url.IsLocalUrl(form.ReturnUrl)) return LocalRedirect(form.ReturnUrl);
                return Redirect(staff ? "/yonetim" : "/panelim");
            }
            if (result.IsNotAllowed && mail.Enabled)
                ModelState.AddModelError("", "Giriş yapabilmek için e-posta adresinizi doğrulayın.");
            else ModelState.AddModelError("", "Giriş yapılamadı. Bilgilerinizi kontrol edin veya daha sonra tekrar deneyin.");
        }
        return View("Credentials", form);
    }

    private static bool IsManagementTarget(string? url) =>
        url == "/yonetim" || url?.StartsWith("/yonetim/", StringComparison.OrdinalIgnoreCase) == true ||
        url?.StartsWith("/yonetim?", StringComparison.OrdinalIgnoreCase) == true;

    [HttpGet("/kayit")]
    public IActionResult Register(string? returnUrl)
    {
        ViewBag.Register = true;
        return View("Credentials", new Credentials { ReturnUrl = returnUrl });
    }

    [HttpPost("/kayit"), EnableRateLimiting("account-mail")]
    public async Task<IActionResult> Register(Credentials form)
    {
        ViewBag.Register = true;
        if (!ModelState.IsValid) return View("Credentials", form);
        var user = new IdentityUser { UserName = form.Email.Trim(), Email = form.Email.Trim() };
        var result = await users.CreateAsync(user, form.Password);
        if (result.Succeeded)
        {
            if (mail.Enabled)
            {
                await SendConfirmation(user);
                return RedirectToAction(nameof(ConfirmRequest), new { sent = true });
            }
            await signIn.SignInAsync(user, false);
            return Url.IsLocalUrl(form.ReturnUrl) ? LocalRedirect(form.ReturnUrl) : Redirect("/panelim");
        }
        ModelState.AddModelError("", "Kayıt oluşturulamadı. 12 veya daha uzun, büyük ve küçük harf ve rakam içeren bir parola girin veya giriş yapmayı deneyin.");
        return View("Credentials", form);
    }

    [HttpGet("/eposta-dogrulama")]
    public IActionResult ConfirmRequest(bool sent = false)
    {
        if (!mail.Enabled) return NotFound();
        ViewBag.Confirmation = true;
        ViewBag.Sent = sent;
        return View("EmailRequest", new AccountEmailForm());
    }

    [HttpPost("/eposta-dogrulama"), EnableRateLimiting("account-mail")]
    public async Task<IActionResult> ConfirmRequest(AccountEmailForm form)
    {
        if (!mail.Enabled) return NotFound();
        ViewBag.Confirmation = true;
        if (!ModelState.IsValid) return View("EmailRequest", form);
        var user = await users.FindByEmailAsync(form.Email.Trim());
        if (user != null && !user.EmailConfirmed) await SendConfirmation(user);
        return RedirectToAction(nameof(ConfirmRequest), new { sent = true });
    }

    [HttpGet("/eposta-onayla"), ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public IActionResult ConfirmEmail(string? userId, string? token)
    {
        if (!mail.Enabled) return NotFound();
        if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(token)) return BadRequest();
        return View("ConfirmEmail", new ResetPasswordForm { UserId = userId, Token = token });
    }

    [HttpPost("/eposta-onayla"), EnableRateLimiting("account-mail")]
    public async Task<IActionResult> ConfirmEmailPost(string? userId, string? token)
    {
        if (!mail.Enabled) return NotFound();
        if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(token) || userId.Length > 100 || token.Length > 4000)
            return BadRequest();
        var user = await users.FindByIdAsync(userId);
        var result = user != null && (await users.ConfirmEmailAsync(user, token)).Succeeded;
        TempData["AccountMessage"] = result ? "E-posta adresiniz doğrulandı. Giriş yapabilirsiniz."
            : "Doğrulama bağlantısı geçersiz veya süresi dolmuş. Yeni bağlantı isteyebilirsiniz.";
        return RedirectToAction(nameof(Login));
    }

    [HttpGet("/parolami-unuttum")]
    public IActionResult Forgot(bool sent = false)
    {
        if (!mail.Enabled) return NotFound();
        ViewBag.Sent = sent;
        return View("EmailRequest", new AccountEmailForm());
    }

    [HttpPost("/parolami-unuttum"), EnableRateLimiting("account-mail")]
    public async Task<IActionResult> Forgot(AccountEmailForm form)
    {
        if (!mail.Enabled) return NotFound();
        if (!ModelState.IsValid) return View("EmailRequest", form);
        var user = await users.FindByEmailAsync(form.Email.Trim());
        if (user is { EmailConfirmed: true, Email: not null })
        {
            var token = await users.GeneratePasswordResetTokenAsync(user);
            await mail.SendLink(user.Email, "Nesiller Portalı parola sıfırlama",
                "Yeni parola belirlemek için bağlantıyı açın.",
                Url.Action(nameof(Reset), new { userId = user.Id, token })!);
        }
        return RedirectToAction(nameof(Forgot), new { sent = true });
    }

    [HttpGet("/parola-sifirla"), ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public IActionResult Reset(string? userId, string? token)
    {
        if (!mail.Enabled) return NotFound();
        if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(token)) return BadRequest();
        return View(new ResetPasswordForm { UserId = userId, Token = token });
    }

    [HttpPost("/parola-sifirla"), EnableRateLimiting("account-mail"), ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Reset(ResetPasswordForm form)
    {
        if (!mail.Enabled) return NotFound();
        if (!ModelState.IsValid) return View(form);
        var user = await users.FindByIdAsync(form.UserId);
        if (user != null && (await users.ResetPasswordAsync(user, form.Token, form.Password)).Succeeded)
        {
            TempData["AccountMessage"] = "Parolanız değiştirildi. Yeni parolanızla giriş yapın.";
            return RedirectToAction(nameof(Login));
        }
        ModelState.AddModelError("", "Parola değiştirilemedi. Bağlantıyı ve parola kurallarını kontrol edin veya yeni bağlantı isteyin.");
        return View(form);
    }

    private async Task SendConfirmation(IdentityUser user)
    {
        var token = await users.GenerateEmailConfirmationTokenAsync(user);
        await mail.SendLink(user.Email!, "Nesiller Portalı e-posta doğrulama",
            "Hesabınızı doğrulamak için bağlantıyı açın.",
            Url.Action(nameof(ConfirmEmail), new { userId = user.Id, token })!);
    }

    [Authorize, HttpPost("/cikis")]
    public async Task<IActionResult> Logout()
    {
        await signIn.SignOutAsync();
        return Redirect("/");
    }

    [HttpGet("/yetki-yok")]
    public IActionResult Denied() => StatusCode(403, "Bu işlem için yetkiniz yok.");

    [Authorize, HttpGet("/panelim")]
    public async Task<IActionResult> Dashboard()
    {
        var id = users.GetUserId(User)!;
        var studies = await db.Studies.AsNoTracking().Where(x => x.UserId == id).OrderByDescending(x => x.Opened).ToArrayAsync();
        var submissions = await db.Submissions.AsNoTracking().Where(x => x.UserId == id).OrderByDescending(x => x.Created).ToArrayAsync();
        var savedIds = await db.Bookmarks.Where(x => x.UserId == id).Select(x => x.ResourceId).ToArrayAsync();
        var enrolled = await db.Enrollments.Where(x => x.UserId == id).Select(x => x.CourseId).ToArrayAsync();
        return View(new DashboardModel(store.Courses, studies, submissions, store.Resources.Where(r => savedIds.Contains(r.Id)).ToArray(),
            store.Notices, store.Courses.Where(c => enrolled.Contains(c.Id)).ToArray()));
    }

    [Authorize, HttpPost("/egitimler/{id}/katil")]
    public async Task<IActionResult> Enroll(string id)
    {
        var course = store.Courses.SingleOrDefault(c => c.Id == id);
        if (course == null || !course.RequiresEnrollment) return NotFound();
        var userId = users.GetUserId(User)!;
        var created = DateTime.UtcNow;
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "Enrollments" ("UserId", "CourseId", "Created")
            VALUES ({userId}, {id}, {created}) ON CONFLICT ("UserId", "CourseId") DO NOTHING
            """);
        return Redirect($"/egitimler/{id}/ders/1");
    }

    [Authorize, HttpPost("/panelim/ders")]
    public async Task<IActionResult> Track(string id, int number, bool complete)
    {
        var course = store.Courses.SingleOrDefault(x => x.Id == id);
        if (course == null || number < 1 || number > course.Lessons.Length) return NotFound();
        if (!await access.CanRead(course, User)) return Forbid();
        var userId = users.GetUserId(User)!;
        var now = DateTime.UtcNow;
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "Studies" ("UserId", "CourseId", "Number", "Complete", "Opened")
            VALUES ({userId}, {id}, {number}, {complete}, {now})
            ON CONFLICT ("UserId", "CourseId", "Number") DO UPDATE SET
                "Complete" = "Studies"."Complete" OR EXCLUDED."Complete",
                "Opened" = GREATEST("Studies"."Opened", EXCLUDED."Opened")
            """);
        return Redirect($"/egitimler/{id}/ders/{number}");
    }

    [Authorize, HttpPost("/kaynak-isaretle")]
    public async Task<IActionResult> Bookmark(string id, bool remove)
    {
        if (!store.Resources.Any(x => x.Id == id)) return NotFound();
        var userId = users.GetUserId(User)!;
        if (remove)
            await db.Bookmarks.Where(x => x.UserId == userId && x.ResourceId == id).ExecuteDeleteAsync();
        else
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO "Bookmarks" ("UserId", "ResourceId") VALUES ({userId}, {id})
                ON CONFLICT ("UserId", "ResourceId") DO NOTHING
                """);
        return remove ? Redirect("/panelim") : Redirect($"/kaynaklar/{id}");
    }

    [Authorize, HttpGet("/basvuru/{id}")]
    public IActionResult Apply(string id)
    {
        var notice = Opportunity(id);
        return notice == null ? NotFound() : View(notice);
    }

    [Authorize, HttpPost("/basvuru/{id}")]
    public async Task<IActionResult> Apply(string id, string? motivation, bool confirmed)
    {
        var notice = Opportunity(id);
        if (notice == null) return NotFound();
        if (notice.Deadline is not DateOnly deadline || deadline < PortalTime.Today)
            ModelState.AddModelError("", "Bu başvuruya katılım kapalı.");
        if (string.IsNullOrWhiteSpace(motivation) || motivation.Length > 1500 || !confirmed)
            ModelState.AddModelError("", "Katılım gerekçesi ve onay gerekli. En fazla 1500 karakter yazabilirsiniz.");
        if (!ModelState.IsValid) return View(notice);
        var userId = users.GetUserId(User)!;
        var timestamp = DateTime.UtcNow;
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "Submissions" ("UserId", "Opportunity", "Motivation", "Status", "Created")
            VALUES ({userId}, {id}, {motivation!.Trim()}, {"Alındı"}, {timestamp})
            ON CONFLICT ("UserId", "Opportunity") DO NOTHING
            """);
        TempData["Message"] = "Başvurunuz kayıtlı. Durumunu Başvurularım bölümünde takip edebilirsiniz.";
        return Redirect("/panelim#basvurular");
    }

    [Authorize(Roles = PanelAccess.Roles), HttpGet("/yonetim/parolam")]
    public IActionResult ManagementPassword() => View("Profile", new PasswordChange());

    [Authorize(Roles = PanelAccess.Roles), HttpPost("/yonetim/parolam")]
    public Task<IActionResult> ManagementPassword(PasswordChange form, string? repeat) =>
        ChangePassword(form, repeat, management: true);

    [Authorize, HttpGet("/profil")]
    public IActionResult Profile() => View(new PasswordChange());

    [Authorize, HttpPost("/profil")]
    public Task<IActionResult> Profile(PasswordChange form, string? repeat) => ChangePassword(form, repeat, management: false);

    private async Task<IActionResult> ChangePassword(PasswordChange form, string? repeat, bool management)
    {
        if (form.New != repeat) ModelState.AddModelError("", "Yeni parolalar eşleşmiyor.");
        if (!ModelState.IsValid) return View("Profile", form);
        var user = await users.GetUserAsync(User);
        if (user == null) return Challenge();
        var result = await users.ChangePasswordAsync(user, form.Current, form.New);
        if (!result.Succeeded)
        {
            ModelState.AddModelError("", "Parola değiştirilemedi. Mevcut parolanızı ve yeni parolanın koşullarını kontrol edin.");
            return View("Profile", form);
        }
        await signIn.RefreshSignInAsync(user);
        TempData["Message"] = "Parola güncellendi.";
        return RedirectToAction(management ? nameof(ManagementPassword) : nameof(Profile));
    }

    private Notice? Opportunity(string id) => store.Notices.SingleOrDefault(x => x.Id == id && x.Category is "Etkinlik" or "Gönüllülük");
}
