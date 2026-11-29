using System.Net;
using System.Net.Mail;

namespace Nesiller.Services;

public class AccountMail(IConfiguration configuration, IWebHostEnvironment environment, ILogger<AccountMail> logger)
{
    public bool Enabled => configuration.GetValue<bool>("Mail:Enabled");

    public Uri CheckConfiguration()
    {
        if (!Uri.TryCreate(configuration["Mail:PublicBaseUrl"], UriKind.Absolute, out var uri) ||
            (uri.Scheme != "https" && !(uri.IsLoopback && uri.Scheme == "http")) ||
            uri.AbsolutePath != "/" || !string.IsNullOrEmpty(uri.UserInfo) ||
            !string.IsNullOrEmpty(uri.Query) || !string.IsNullOrEmpty(uri.Fragment))
            throw new InvalidOperationException("Mail__PublicBaseUrl için portalın HTTPS ana adresini girin. Yerel denemede localhost kullanılabilir.");
        if (!MailAddress.TryCreate(configuration["Mail:From"], out _))
            throw new InvalidOperationException("Mail__From için bir gönderici e-posta adresi girin.");
        if (PickupDirectory() == null && string.IsNullOrWhiteSpace(configuration["Mail:Host"]))
            throw new InvalidOperationException("Mail__Host için SMTP sunucusunu girin.");
        return uri;
    }

    public async Task SendLink(string recipient, string subject, string intro, string relativeUrl)
    {
        if (!Enabled) return;
        var url = new Uri(CheckConfiguration(), relativeUrl);
        using var message = new MailMessage(configuration["Mail:From"]!, recipient, subject,
            $"{intro}\n\n{url.AbsoluteUri}\n\nBu isteği siz yapmadıysanız e-postayı yok sayabilirsiniz.");
        using var smtp = new SmtpClient();
        if (PickupDirectory() is string pickup)
        {
            Directory.CreateDirectory(pickup);
            smtp.DeliveryMethod = SmtpDeliveryMethod.SpecifiedPickupDirectory;
            smtp.PickupDirectoryLocation = pickup;
        }
        else
        {
            smtp.Host = configuration["Mail:Host"]!;
            smtp.Port = configuration.GetValue("Mail:Port", 587);
            smtp.EnableSsl = configuration.GetValue("Mail:EnableSsl", true);
            if (configuration["Mail:User"] is string user)
                smtp.Credentials = new NetworkCredential(user, configuration["Mail:Password"]);
        }

        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            await smtp.SendMailAsync(message, timeout.Token);
        }
        catch (Exception error) when (error is SmtpException or OperationCanceledException or IOException or UnauthorizedAccessException)
        {
            logger.LogError("Hesap e-postası gönderilemedi. Hata türü: {ErrorType}", error.GetType().Name);
        }
    }

    private string? PickupDirectory() => environment.IsDevelopment() &&
        configuration.GetValue<bool>("Mail:LocalOutbox")
            ? Path.Combine(environment.ContentRootPath, "App_Data", "MailOutbox")
            : null;
}
