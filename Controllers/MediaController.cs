using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Nesiller.Services;

namespace Nesiller.Controllers;

[Authorize(Roles = "Admin,Editor,Instructor")]
[Route("yonetim/medya")]
public class MediaController(IWebHostEnvironment environment) : Controller
{
    private const long MaxBytes = 50 * 1024 * 1024;

    [HttpGet("")]
    public IActionResult Index() => View("~/Views/Admin/Media.cshtml");

    [HttpPost("")]
    [RequestSizeLimit(MaxBytes + 65536)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxBytes)]
    public async Task<IActionResult> Upload(IFormFile? file, bool privateLesson, CancellationToken cancellation)
    {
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

        var directory = privateLesson ? CourseAccess.DirectoryPath(environment) : Path.Combine(environment.WebRootPath, "media");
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
        TempData["MediaUrl"] = (privateLesson ? CourseAccess.PrivatePrefix : "/media/") + name;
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
