using System.ComponentModel.DataAnnotations;

namespace Nesiller.Models;

public class SiteAppearance
{
    [Required, StringLength(100)] public string Brand { get; set; } = "Nesillerin Eğitimi ve Farkındalık Derneği";
    [StringLength(500)] public string? Logo { get; set; }
    [Required, StringLength(100)] public string HeroTitle { get; set; } = "Bilgiye ulaş, birlikte geliş.";
    [Required, StringLength(180)] public string HeroSubtitle { get; set; } = "Eğitimler, kaynaklar ve projeler tek bir yerde.";
    [Required, StringLength(160)] public string Footer { get; set; } = "Öğrenmeye ve paylaşmaya sen de katıl.";
    public bool ShowTopics { get; set; } = true;
    public bool ShowCourses { get; set; } = true;
    public bool ShowResources { get; set; } = true;
    public bool ShowProjects { get; set; } = true;
    public bool ShowYouth { get; set; } = true;
    public bool ShowNews { get; set; } = true;
}
