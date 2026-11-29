namespace Nesiller.Models;

public record Resource(string Id, string Title, string Type, string CourseId, string Summary, string? ProjectId = null, string? File = null, string? Cover = null, string Language = "Türkçe", string? Author = null, string? Usage = null)
{
    public string? FileUrl => File ?? (PortalContent.Resources.Any(r => r.Id == Id && r.CourseId == CourseId) ? $"/media/{CourseId}-1.pdf" : null);
    public string FileType => Path.GetExtension(FileUrl?.Split('?', '#')[0])?.TrimStart('.').ToUpperInvariant() is { Length: > 0 } type ? type : "Dosya";
    public string CoverUrl => Cover ?? (Course.Catalog.Any(c => c.Id == CourseId) ? $"/media/{CourseId}-kitap.webp" : "/media/logo.webp");
}
public record Project(string Id, string Title, string Summary, string Image, string Status, string? Activities = null, string? Partners = null, string[]? Gallery = null)
{
    public string ImageUrl => Image is "proje" or "gencler" ? $"/media/{Image}.webp" : Image;
}
public record PortalPage(string Title, string Intro, string Kind);

public static class PortalContent
{
    public static readonly Resource[] Resources =
    [
        new("degerler-rehberi", "Değerler Eğitimi Rehberi", "Rehberler", "degerler", "Sınıfta empati ve paylaşma üzerine uygulanabilir bir etkinlik."),
        new("akran-destegi", "Akran Desteği Etkinlikleri", "Etkinlik Planları", "akran", "Güvenli okullar için grup çalışması ve akran desteği etkinliği."),
        new("kapsayici-uygulamalar", "Kapsayıcı Uygulama Örnekleri", "Rehberler", "kapsayici", "Sınıfta farklı öğrenme ihtiyaçlarına uygun katılım yolları.")
    ];
    public static readonly Project[] Projects =
    [
        new("gonullu-ogretmenler", "Gönüllü Öğretmenlerle Değerler Eğitimi", "Öğretmenlerin katkılarıyla değerler eğitimini destekleyen atölye ve etkinlikler.", "proje", "Devam Eden"),
        new("kapsayici-yasam", "Gençlerle Kapsayıcı Yaşam", "Gençlerin birlikte öğrenme, üretme ve katılım deneyimlerini güçlendiren çalışmalar.", "gencler", "Tamamlanan")
    ];
    public static IEnumerable<Resource> Outputs(string id) =>
        Resources.Where(r => id == "gonullu-ogretmenler" ? r.CourseId == "degerler" : r.CourseId != "degerler");
}
