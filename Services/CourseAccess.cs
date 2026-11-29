using System.Security.Claims;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Nesiller.Data;
using Nesiller.Models;

namespace Nesiller.Services;

public class CourseAccess(PortalDb db, IWebHostEnvironment environment)
{
    public const string PrivatePrefix = "/ozel-medya/";

    public static bool IsPrivate(string? path) => path?.StartsWith(PrivatePrefix, StringComparison.Ordinal) == true;

    public static bool ValidPrivatePath(string? path) => path != null &&
        Regex.IsMatch(path, @"^/ozel-medya/[a-zA-Z0-9_-]+\.(pdf|mp4|vtt)$", RegexOptions.CultureInvariant);

    public static bool MatchesPrivateExtension(string? path, string extension) =>
        ValidPrivatePath(path) && path!.EndsWith(extension, StringComparison.Ordinal);

    public static string DirectoryPath(IWebHostEnvironment host) => Path.Combine(host.ContentRootPath, "OzelMedya");

    public string? Resolve(string path)
    {
        if (!ValidPrivatePath(path)) return null;
        var name = path[PrivatePrefix.Length..];
        var uploaded = Path.Combine(DirectoryPath(environment), name);
        return File.Exists(uploaded) ? uploaded : null;
    }

    public Task<bool> CanRead(Course course, ClaimsPrincipal user) =>
        !course.RequiresEnrollment || user.IsInRole("Admin") || user.IsInRole("Editor") || user.IsInRole("Instructor")
            ? Task.FromResult(true)
            : user.FindFirstValue(ClaimTypes.NameIdentifier) is string id
                ? db.Enrollments.AnyAsync(x => x.UserId == id && x.CourseId == course.Id)
                : Task.FromResult(false);
}
