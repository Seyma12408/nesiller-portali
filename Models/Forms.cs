using System.ComponentModel.DataAnnotations;
using Nesiller.Data;

namespace Nesiller.Models;

public class Credentials
{
    [Required, EmailAddress, StringLength(254)] public string Email { get; set; } = "";
    [Required, StringLength(128), DataType(DataType.Password)] public string Password { get; set; } = "";
    public string? ReturnUrl { get; set; }
}

public class EditContent
{
    public string? Revision { get; set; }
    [Required, StringLength(160)] public string Title { get; set; } = "";
    [Required, StringLength(4000)] public string Summary { get; set; } = "";
    [StringLength(160)] public string? Category { get; set; }
    [StringLength(160)] public string? Audience { get; set; }
    [StringLength(2000)] public string? Image { get; set; }
    [StringLength(2000)] public string? File { get; set; }
    [StringLength(80)] public string? CourseId { get; set; }
    [StringLength(80)] public string? ProjectId { get; set; }
    [StringLength(4000)] public string? Extra { get; set; }
    [StringLength(4000)] public string? Partners { get; set; }
    [StringLength(4000)] public string? Gallery { get; set; }
    [StringLength(100)] public string? Level { get; set; }
    [StringLength(100)] public string? Format { get; set; }
    [Range(1, 10000)] public int? Duration { get; set; }
    [StringLength(160)] public string? Author { get; set; }
    public DateOnly? Deadline { get; set; }
    public DateOnly? Date { get; set; }
    public string State { get; set; } = "Taslak";
    public bool RequiresEnrollment { get; set; }
    public bool Featured { get; set; }
    public LessonInput[] Lessons { get; set; } = [];
}

public class LessonInput
{
    public int? OriginalNumber { get; set; }
    [StringLength(160)] public string? Title { get; set; }
    [StringLength(4000)] public string? Prompt { get; set; }
    [StringLength(2000)] public string? Video { get; set; }
    [StringLength(2000)] public string? Material { get; set; }
    [StringLength(120)] public string? Module { get; set; }
    [StringLength(2000)] public string? Captions { get; set; }
    [StringLength(6000)] public string? Transcript { get; set; }
}

public record Notice(string Id, string Title, string Summary, string Category, string? Image, DateOnly? Date, DateOnly? Deadline);
public record DashboardModel(Course[] Courses, Study[] Studies, Submission[] Submissions, Resource[] Saved, Notice[] Notices, Course[]? Enrolled = null);

public static class PortalTime
{
    public static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow.AddHours(3));
}

public class PasswordChange
{
    [Required, StringLength(128), DataType(DataType.Password)] public string Current { get; set; } = "";
    [Required, StringLength(128, MinimumLength = 12), DataType(DataType.Password)] public string New { get; set; } = "";
}

public class ContactInput
{
    [Required, StringLength(120)] public string Name { get; set; } = "";
    [Required, StringLength(254), EmailAddress] public string Email { get; set; } = "";
    [Required, StringLength(2000)] public string Message { get; set; } = "";
}

public record ContentCount(string Kind, string State, int Count);
public record AdminDashboard(ContentCount[] Counts, int? PendingSubmissions, AdminSubmissionRow[] RecentSubmissions);

public class AccountEmailForm
{
    [Required, EmailAddress, StringLength(254)]
    public string Email { get; set; } = "";
}

public class ResetPasswordForm
{
    [Required, StringLength(100)] public string UserId { get; set; } = "";
    [Required, StringLength(4000)] public string Token { get; set; } = "";
    [Required, StringLength(128, MinimumLength = 12), DataType(DataType.Password)]
    public string Password { get; set; } = "";
    [Required, Compare(nameof(Password), ErrorMessage = "Parolalar aynı olmalı."), DataType(DataType.Password)]
    public string Confirm { get; set; } = "";
}
