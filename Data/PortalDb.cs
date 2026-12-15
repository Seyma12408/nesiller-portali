using System.Text.Json;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Nesiller.Models;

namespace Nesiller.Data;

public class PortalDb(DbContextOptions<PortalDb> options) : IdentityDbContext(options)
{
    public DbSet<AdminActivity> AdminActivities => Set<AdminActivity>();
    public DbSet<ContentEntry> Content => Set<ContentEntry>();
    public DbSet<Enrollment> Enrollments => Set<Enrollment>();
    public DbSet<Study> Studies => Set<Study>();
    public DbSet<Submission> Submissions => Set<Submission>();
    public DbSet<Bookmark> Bookmarks => Set<Bookmark>();
    public DbSet<ContactMessage> ContactMessages => Set<ContactMessage>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b);
        b.Entity<AdminActivity>().HasIndex(x => x.Created);
        b.Entity<ContentEntry>().HasKey(x => new { x.Kind, x.Id });
        b.Entity<Enrollment>().HasKey(x => new { x.UserId, x.CourseId });
        b.Entity<Study>().HasKey(x => new { x.UserId, x.CourseId, x.Number });
        b.Entity<Submission>().HasKey(x => new { x.UserId, x.Opportunity });
        b.Entity<Bookmark>().HasKey(x => new { x.UserId, x.ResourceId });
    }
}

public class ContentEntry
{
    public string Kind { get; set; } = "";
    public string Id { get; set; } = "";
    public string Json { get; set; } = "";
    public string State { get; set; } = "Taslak";
    public bool Featured { get; set; }
}

public class Enrollment
{
    public string UserId { get; set; } = "";
    public string CourseId { get; set; } = "";
    public DateTime Created { get; set; }
}

public class Study
{
    public string UserId { get; set; } = "";
    public string CourseId { get; set; } = "";
    public int Number { get; set; }
    public bool Complete { get; set; }
    public DateTime Opened { get; set; }
}

public class Submission
{
    public string UserId { get; set; } = "";
    public string Opportunity { get; set; } = "";
    public string Motivation { get; set; } = "";
    public string Status { get; set; } = "Alındı";
    public DateTime Created { get; set; }
}

public class Bookmark
{
    public string UserId { get; set; } = "";
    public string ResourceId { get; set; } = "";
}

public class ContactMessage
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public string Email { get; set; } = "";
    public string Message { get; set; } = "";
    public DateTime Received { get; set; }
    public bool Read { get; set; }
    public bool Archived { get; set; }
}

public class ContentStore(PortalDb db)
{
    private readonly Dictionary<string, ContentEntry[]> cache = new();
    public static readonly string[] Kinds = ["egitim", "kaynak", "proje", "duyuru"];
    public static readonly string[] States = ["Taslak", "İncelemede", "Yayımlandı"];
    public static readonly string[] SubmissionStates = ["Alındı", "Değerlendiriliyor", "Sonuçlandı"];

    public ContentEntry[] Entries(string kind) => cache.TryGetValue(kind, out var list)
        ? list : cache[kind] = db.Content.AsNoTracking().Where(x => x.Kind == kind).OrderBy(x => x.Id).ToArray();

    private T[] Published<T>(string kind, bool featured = false) => Entries(kind)
        .Where(x => x.State == "Yayımlandı" && (!featured || x.Featured))
        .OrderByDescending(x => x.Featured)
        .Select(x => JsonSerializer.Deserialize<T>(x.Json)!)
        .ToArray();

    public SiteAppearance Appearance => Entries("site").SingleOrDefault(x => x.Id == "appearance") is ContentEntry row
        ? JsonSerializer.Deserialize<SiteAppearance>(row.Json) ?? new() : new();

    public Course[] Courses => Published<Course>("egitim");
    public Resource[] Resources => Published<Resource>("kaynak");
    public Project[] Projects => Published<Project>("proje");
    public Notice[] Notices => Published<Notice>("duyuru");
    public Course[] FeaturedCourses => Published<Course>("egitim", featured: true);
    public Resource[] FeaturedResources => Published<Resource>("kaynak", featured: true);
    public Project[] FeaturedProjects => Published<Project>("proje", featured: true);

    public Resource[] Outputs(string id) => Projects.Any(p => p.Id == id)
        ? Resources.Where(r => r.ProjectId == id).ToArray() : [];

}

public class AdminActivity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public DateTime Created { get; set; } = DateTime.UtcNow;
    public string Actor { get; set; } = "";
    public string Action { get; set; } = "";
    public string Target { get; set; } = "";
}
