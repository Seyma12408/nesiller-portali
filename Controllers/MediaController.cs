using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Nesiller.Services;
using Nesiller.Data;
using Nesiller.Models;
using Microsoft.EntityFrameworkCore;
using System.Text.RegularExpressions;

namespace Nesiller.Controllers;

[Authorize(Roles = PanelAccess.Roles)]
[Route("yonetim/medya")]
public class MediaController(IWebHostEnvironment environment, PortalDb db) : Controller
{
    private const long MaxBytes = 50 * 1024 * 1024;

    [HttpGet("")]
    public IActionResult Index(string? q = null, bool archive = false)
    {
        if (!PanelAccess.Allows(User, "medya", "view")) return Forbid();
        ViewBag.Query = q;
        ViewBag.Archive = archive;
        var references = db.Content.AsNoTracking().Select(x => x.Json).ToArray();
        var files = new[] { false, true }.SelectMany(privateLesson =>
        {
            var directory = GetDirectory(privateLesson, archive);
            if (!Directory.Exists(directory)) return [];
            return Directory.EnumerateFiles(directory, "icerik-*").Where(path => IsUpload(Path.GetFileName(path)))
                .Select(path =>
                {
                    var file = new FileInfo(path);
                    var link = GetLink(file.Name, privateLesson);
                    return new MediaItem(file.Name, link, privateLesson, archive, file.Length,
                        references.Any(text => text.Contains(link, StringComparison.Ordinal)));
                });
        }).Where(file => string.IsNullOrWhiteSpace(q) || file.Name.Contains(q.Trim(), StringComparison.OrdinalIgnoreCase))
          .OrderBy(file => file.Name).ToArray();
        return View("~/Views/Admin/Media.cshtml", files);
    }

    [Authorize(Roles = "Admin,Editor,Staff")]
    [HttpPost("arsiv")]
    public async Task<IActionResult> Archive(string name, bool privateLesson, bool restore)
    {
        if (!PanelAccess.Allows(User, "medya", "archive")) return Forbid();
        if (!IsUpload(name)) return NotFound();
        var link = GetLink(name, privateLesson);
        if (!restore && await db.Content.AnyAsync(x => x.Json.Contains(link)))
        {
            TempData["MediaMessage"] = "Bu dosya bir içerikte kullanılıyor. Önce içerikteki bağlantıyı değiştirin.";
            return RedirectToAction(nameof(Index));
        }
        var source = Path.Combine(GetDirectory(privateLesson, restore), name);
        if (!System.IO.File.Exists(source)) return NotFound();
        var destination = GetDirectory(privateLesson, !restore);
        Directory.CreateDirectory(destination);
        try { System.IO.File.Move(source, Path.Combine(destination, name)); }
        catch (IOException) { return Conflict("Dosya taşınamadı. Listeyi yenileyip tekrar deneyin."); }
        TempData["MediaMessage"] = restore ? "Dosya geri alındı." : "Dosya arşive taşındı.";
        return RedirectToAction(nameof(Index), new { archive = restore });
    }

    private static bool IsUpload(string name) =>
        Regex.IsMatch(name ?? "", @"\Aicerik-[a-f0-9]{32}\.(jpg|jpeg|png|webp|pdf|mp4|vtt)\z", RegexOptions.CultureInvariant);

    private static string GetLink(string name, bool privateLesson) =>
        (privateLesson ? CourseAccess.PrivatePrefix : "/media/") + name;

    private string GetDirectory(bool privateLesson, bool archive) => archive
        ? Path.Combine(environment.ContentRootPath, "App_Data", "MediaArchive", privateLesson ? "private" : "public")
        : privateLesson ? CourseAccess.DirectoryPath(environment) : Path.Combine(environment.WebRootPath, "media");

    [HttpPost("")]
    [RequestSizeLimit(MaxBytes + 65536)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxBytes)]
    public async Task<IActionResult> Upload(IFormFile? file, bool privateLesson, CancellationToken cancellation)
    {
        if (!PanelAccess.Allows(User, "medya", "edit")) return Forbid();
        if (file == null || file.Length is < 12 or > MaxBytes)
            return InvalidFile("En fazla 50 MB boyutunda bir dosya seçin.");
        await using var input = file.OpenReadStream();
        var header = new byte[12];
        await input.ReadExactlyAsync(header, cancellation);
        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (!ValidSignature(extension, header))
            return InvalidFile("JPEG, PNG, WebP, PDF, MP4 veya WebVTT dosyası yükleyin.");

        if (privateLesson && extension is not (".mp4" or ".pdf" or ".vtt"))
            return InvalidFile("Özel ders dosyası olarak MP4, PDF veya VTT yükleyin.");

        var directory = GetDirectory(privateLesson, false);
        Directory.CreateDirectory(directory);
        var name = $"icerik-{Guid.NewGuid():N}{extension}";
        var temp = Path.Combine(environment.ContentRootPath, "App_Data", name + ".tmp");
        try
        {
            await using (var output = System.IO.File.Create(temp))
            {
                await output.WriteAsync(header, cancellation);
                await input.CopyToAsync(output, cancellation);
            }
            System.IO.File.Move(temp, Path.Combine(directory, name));
        }
        finally
        {
            if (System.IO.File.Exists(temp)) System.IO.File.Delete(temp);
        }
        TempData["MediaUrl"] = GetLink(name, privateLesson);
        return RedirectToAction(nameof(Index));
    }

    private IActionResult InvalidFile(string message)
    {
        ModelState.AddModelError("", message);
        return Index();
    }

    private static bool ValidSignature(string extension, ReadOnlySpan<byte> bytes) => extension switch
    {
        ".jpg" or ".jpeg" => bytes.StartsWith(new byte[] { 255, 216, 255 }),
        ".png" => bytes.StartsWith(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }),
        ".webp" => bytes.StartsWith("RIFF"u8) && bytes[8..].SequenceEqual("WEBP"u8),
        ".pdf" => bytes.StartsWith("%PDF-"u8),
        ".mp4" => bytes[4..8].SequenceEqual("ftyp"u8),
        ".vtt" => bytes.StartsWith("WEBVTT"u8),
        _ => false
    };
}
