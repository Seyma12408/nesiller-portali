namespace Nesiller.Models;

public static class AdminPanel
{
    public static readonly (string Key, string Label, string Icon)[] Content =
    [
        ("egitim", "Eğitimler", "▤"), ("kaynak", "Kaynak Kütüphanesi", "▥"),
        ("proje", "Projeler", "◇"), ("duyuru", "Haberler ve Fırsatlar", "▱")
    ];

    public static string Label(string key) => Content.FirstOrDefault(x => x.Key == key).Label ?? key;
    public static string Badge(string state) => state switch
    {
        "Yayımlandı" or "Sonuçlandı" => "success",
        "İncelemede" or "Değerlendiriliyor" => "warning",
        "Alındı" => "info",
        _ => "neutral"
    };
}

public record AdminListItem(string Kind, string Id, string Title, string State, bool Featured);
public record AdminSubmissionRow(string Opportunity, string Status, DateTime Created);
