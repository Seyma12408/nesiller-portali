namespace Nesiller.Models;

public record Lesson(string Title, string Prompt, string? Video = null, string? Material = null, string? Module = null, string? Captions = null, string? Transcript = null);
public record Course(string Id, string Title, string Topic, string Summary, Lesson[] Lessons, string Audience, string? Cover = null, string Level = "Başlangıç", string Format = "Video eğitim", int? Duration = null, string? Instructor = null, string? Outcomes = null, bool RequiresEnrollment = false)
{
    public string CoverUrl => Cover ?? (Catalog.Any(c => c.Id == Id) ? $"/media/{Id}.webp" : "/media/logo.webp");
    public string? Media(int index, bool video)
    {
        var lesson = Lessons[index - 1];
        var configured = video ? lesson.Video : lesson.Material;
        if (configured != null) return configured;
        var original = Catalog.SingleOrDefault(c => c.Id == Id);
        return original != null && index <= original.Lessons.Length
            ? $"/media/{Id}-{index}.{(video ? "mp4" : "pdf")}" : null;
    }

    public static readonly Course[] Catalog =
    [
        new("degerler", "Değerlerle Birlikte Yaşamak", "Değerler eğitimi", "Sınıfta empatiyi ve paylaşmayı günlük örneklerle keşfedin.",
            [new("Empatiyle dinlemek", "Bir arkadaşın oyuna alınmadığında ne hisseder? Önce onu dinle."), new("Birlikte karar vermek", "Bir sınıf kuralı seçin. Herkesin görüşünü nasıl alırsınız?")], "Öğretmen Adayları"),
        new("akran", "Güvenli ve Destekleyici Okullar", "Akran zorbalığı", "Akran desteğiyle güvenli bir sınıf ortamı kurmanın yolları.",
            [new("Akran desteği", "Yalnız kalan bir arkadaşına nasıl destek olabilirsin?")], "Öğrenciler"),
        new("kapsayici", "Herkes İçin Kapsayıcı Eğitim", "Kapsayıcı eğitim", "Farklı ihtiyaçları gözeten sınıf etkinlikleri tasarlayın.",
            [new("Katılım yolları", "Bir etkinlikte sözlü, yazılı ve görsel yanıt seçenekleri sun.")], "Öğretmenler")
    ];
}
