using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Nesiller.Data;
using Nesiller.Models;

namespace Nesiller.Controllers;

public partial class AdminController
{
    [HttpGet("mesajlar")]
    public async Task<IActionResult> Messages(string? q, string? durum)
    {
        if (!PanelAccess.Allows(User, "mesajlar")) return Forbid();
        var query = db.ContactMessages.AsNoTracking().Where(x => x.Archived == (durum == "arsiv"));
        if (durum == "yeni") query = query.Where(x => !x.Read);
        if (durum == "okundu") query = query.Where(x => x.Read);
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim().ToLowerInvariant();
            query = query.Where(x => x.Name.ToLower().Contains(term) ||
                x.Email.ToLower().Contains(term) || x.Message.ToLower().Contains(term));
        }
        ViewBag.Query = q;
        ViewBag.State = durum;
        return View(await query.OrderByDescending(x => x.Received).Take(100).ToArrayAsync());
    }

    [HttpPost("mesajlar/durum")]
    public async Task<IActionResult> SetMessageStatus(Guid id, string change)
    {
        if (!PanelAccess.Allows(User, "mesajlar", "edit")) return Forbid();
        var item = await db.ContactMessages.FindAsync(id);
        if (item == null) return NotFound();
        var description = change switch
        {
            "read" when !item.Archived && !item.Read => "Mesaj okundu olarak işaretlendi",
            "unread" when !item.Archived && item.Read => "Mesaj okunmadı olarak işaretlendi",
            "archive" when !item.Archived => "Mesaj arşivlendi",
            "restore" when item.Archived => "Mesaj arşivden çıkarıldı",
            _ => null
        };
        if (description == null) return Conflict("Mesajın durumu değişmiş olabilir.");
        if (change is "read" or "unread") item.Read = change == "read";
        else item.Archived = change == "archive";
        Record(description, item.Id.ToString());
        await db.SaveChangesAsync();
        return RedirectToAction(nameof(Messages), new { durum = change == "restore" ? "arsiv" : null });
    }

    [HttpGet("arsiv")]
    public IActionResult Archived(string? q)
    {
        ViewBag.Query = q;
        return View(FindItems(ContentStore.Kinds.Where(kind => PanelAccess.Allows(User, kind, "archive")), q, "Arşivlendi"));
    }

    [Authorize(Roles = "Admin")]
    [HttpPost("{kind}/sil")]
    public async Task<IActionResult> DeleteArchived(string kind, string id, bool confirm)
    {
        if (!ContentStore.Kinds.Contains(kind)) return NotFound();
        if (!confirm) return BadRequest("Silme işlemini onaylayın.");

        await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
        var row = await db.Content.SingleOrDefaultAsync(x => x.Kind == kind && x.Id == id);
        if (row == null) return NotFound();
        if (row.State != "Arşivlendi") return Conflict("Silmeden önce içeriği arşivleyin.");

        var linked = kind switch
        {
            "egitim" => await db.Enrollments.AnyAsync(x => x.CourseId == id) ||
                await db.Studies.AnyAsync(x => x.CourseId == id),
            "kaynak" => await db.Bookmarks.AnyAsync(x => x.ResourceId == id),
            "duyuru" => await db.Submissions.AnyAsync(x => x.Opportunity == id),
            _ => false
        };
        if (!linked && kind is "egitim" or "proje")
        {
            var references = await db.Content.Where(x => x.Kind == "kaynak").Select(x => x.Json).ToArrayAsync();
            linked = references.Select(x => JsonSerializer.Deserialize<Resource>(x))
                .Any(x => kind == "egitim" ? x?.CourseId == id : x?.ProjectId == id);
        }
        if (linked)
        {
            TempData["Message"] = "Bu içeriğe bağlı kayıtlar var. İçerik arşivde tutuldu.";
            return RedirectToAction(nameof(Archived));
        }
        using var document = JsonDocument.Parse(row.Json);
        Record("Arşiv kaydı silindi", document.RootElement.GetProperty("Title").GetString() ?? id);
        db.Content.Remove(row);
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        TempData["Message"] = "Arşiv kaydı kalıcı olarak silindi.";
        return RedirectToAction(nameof(Archived));
    }

    [Authorize(Roles = "Admin")]
    [HttpGet("kullanicilar/{id}/yetkiler")]
    public async Task<IActionResult> Permissions(string id)
    {
        var account = await users.FindByIdAsync(id);
        if (account == null) return NotFound();
        if (!await users.IsInRoleAsync(account, PanelAccess.Staff)) return Forbid();
        var selected = (await users.GetClaimsAsync(account)).Where(x => x.Type == PanelAccess.ClaimType)
            .Select(x => x.Value).ToHashSet();
        return View(new AccountPermissions(account.Id, account.Email ?? account.UserName ?? "", selected));
    }

    [Authorize(Roles = "Admin")]
    [HttpPost("kullanicilar/{id}/yetkiler")]
    public async Task<IActionResult> Permissions(string id, string[] permissions)
    {
        var account = await users.FindByIdAsync(id);
        if (account == null) return NotFound();
        if (!await users.IsInRoleAsync(account, PanelAccess.Staff)) return Forbid();
        var allowed = PanelAccess.Modules.SelectMany(m => PanelAccess.Operations
            .Where(o => PanelAccess.Supports(m.Key, o.Key)).Select(o => m.Key + ":" + o.Key)).ToHashSet();
        var selected = permissions.ToHashSet();
        if (!selected.IsSubsetOf(allowed)) return BadRequest();
        foreach (var module in PanelAccess.Modules)
            if (selected.Any(x => x.StartsWith(module.Key + ":", StringComparison.Ordinal)))
                selected.Add(module.Key + ":view");

        await using var transaction = await db.Database.BeginTransactionAsync();
        var previous = (await users.GetClaimsAsync(account)).Where(x => x.Type == PanelAccess.ClaimType).ToArray();
        if (!(await users.RemoveClaimsAsync(account, previous)).Succeeded ||
            !(await users.AddClaimsAsync(account, selected.Select(x => new Claim(PanelAccess.ClaimType, x)))).Succeeded ||
            !(await users.UpdateSecurityStampAsync(account)).Succeeded) return Conflict();
        Record("Panel yetkileri güncellendi", account.Email + " · " + string.Join(", ", selected.Order()));
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        TempData["Message"] = "Yetkiler kaydedildi.";
        return RedirectToAction(nameof(Permissions), new { id });
    }

    [Authorize(Roles = "Admin")]
    [HttpGet("kullanicilar/{id}/parola")]
    public async Task<IActionResult> ResetAccountPassword(string id)
    {
        var account = await users.FindByIdAsync(id);
        if (account == null) return NotFound();
        ViewBag.Account = account.Email;
        return View(new PasswordChange());
    }

    [Authorize(Roles = "Admin")]
    [HttpPost("kullanicilar/{id}/parola")]
    public async Task<IActionResult> ResetAccountPassword(string id, PasswordChange form, string? repeat)
    {
        var actor = await users.GetUserAsync(User);
        var target = await users.FindByIdAsync(id);
        if (actor == null || target == null) return NotFound();
        ViewBag.Account = target.Email;
        if (form.New != repeat) ModelState.AddModelError("", "Yeni parolalar eşleşmiyor.");
        if (!ModelState.IsValid) return View(form);
        if (!(await signIn.CheckPasswordSignInAsync(actor, form.Current, lockoutOnFailure: true)).Succeeded)
        {
            ModelState.AddModelError("", "Yönetici parolası doğrulanamadı.");
            return View(form);
        }
        await using var transaction = await db.Database.BeginTransactionAsync();
        var token = await users.GeneratePasswordResetTokenAsync(target);
        var result = await users.ResetPasswordAsync(target, token, form.New);
        if (!result.Succeeded)
        {
            ModelState.AddModelError("", "Yeni parola portalın parola kurallarını karşılamıyor veya hesap değişti.");
            return View(form);
        }
        Record("Yönetici parola sıfırladı", target.Email ?? target.Id);
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        if (actor.Id == target.Id) await signIn.RefreshSignInAsync(target);
        TempData["Message"] = "Hesap parolası güncellendi.";
        return RedirectToAction(nameof(Users));
    }
}
