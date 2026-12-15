using Microsoft.AspNetCore.StaticFiles;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Nesiller.Data;
using Nesiller.Services;

var builder = WebApplication.CreateBuilder(args);
builder.Logging.AddFilter("Microsoft.AspNetCore.Hosting.Diagnostics", LogLevel.Warning);
builder.Services.Configure<DataProtectionTokenProviderOptions>(options => options.TokenLifespan = TimeSpan.FromHours(2));
var dataDirectory = Path.Combine(builder.Environment.ContentRootPath, "App_Data");
Directory.CreateDirectory(dataDirectory);
var connection = builder.Configuration.GetConnectionString("Portal")
    ?? throw new InvalidOperationException("PostgreSQL bağlantısını ConnectionStrings__Portal ile ayarlayın. Kurulum adımları README.md dosyasında.");
builder.Services.AddDbContext<PortalDb>(o => o.UseNpgsql(connection));
builder.Services.AddScoped<ContentStore>();
builder.Services.AddScoped<CourseAccess>();
builder.Services.AddScoped<AccountMail>();
builder.Services.AddIdentity<IdentityUser, IdentityRole>(options =>
{
    options.User.RequireUniqueEmail = true;
    options.SignIn.RequireConfirmedEmail = builder.Configuration.GetValue<bool>("Mail:Enabled");
    options.Lockout.MaxFailedAccessAttempts = 5;
    options.Password.RequiredLength = 12;
    options.Password.RequireNonAlphanumeric = false;
}).AddEntityFrameworkStores<PortalDb>().AddDefaultTokenProviders();
builder.Services.Configure<SecurityStampValidatorOptions>(options => options.ValidationInterval = TimeSpan.Zero);
builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/giris";
    options.AccessDeniedPath = "/yetki-yok";
    options.Cookie.SameSite = SameSiteMode.Lax;
});
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = 429;
    options.AddPolicy("account-mail", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 6, Window = TimeSpan.FromMinutes(15), QueueLimit = 0 }));
    options.AddPolicy("contact", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 5, Window = TimeSpan.FromMinutes(15), QueueLimit = 0 }));
});
builder.Services.AddControllersWithViews(options => options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute()));

var app = builder.Build();
using (var scope = app.Services.CreateScope())
{
    var mail = scope.ServiceProvider.GetRequiredService<AccountMail>();
    if (mail.Enabled) mail.CheckConfiguration();
    var db = scope.ServiceProvider.GetRequiredService<PortalDb>();
    await db.Database.MigrateAsync();
    await DemoContent.Apply(db);
    var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
    foreach (var name in new[] { "Admin", "Editor", "Instructor", "Staff" })
        if (!await roles.RoleExistsAsync(name)) await roles.CreateAsync(new IdentityRole(name));

    var email = app.Configuration["Portal:AdminEmail"];
    var password = app.Configuration["Portal:AdminPassword"];
    if (!string.IsNullOrWhiteSpace(email) && !string.IsNullOrWhiteSpace(password))
    {
        var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
        if ((await users.GetUsersInRoleAsync("Admin")).Count == 0)
        {
            if (await users.FindByEmailAsync(email) is not null)
                throw new InvalidOperationException("Yönetici kurulumu için henüz kayıtlı olmayan bir e-posta girin.");
            var admin = new IdentityUser { UserName = email, Email = email };
            var created = await users.CreateAsync(admin, password);
            if (!created.Succeeded) throw new InvalidOperationException(string.Join(" ", created.Errors.Select(e => e.Description)));
            var assigned = await users.AddToRoleAsync(admin, "Admin");
            if (!assigned.Succeeded)
            {
                await users.DeleteAsync(admin);
                throw new InvalidOperationException("Yönetici rolü atanamadı.");
            }
        }
    }
}

app.Use(async (context, next) =>
{
    context.Response.Headers.XContentTypeOptions = "nosniff";
    context.Response.Headers["Referrer-Policy"] = "no-referrer";
    await next();
});
var mediaTypes = new FileExtensionContentTypeProvider();
mediaTypes.Mappings[".vtt"] = "text/vtt";
app.UseStaticFiles(new StaticFileOptions { ContentTypeProvider = mediaTypes });
app.UseRouting();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.Run();
