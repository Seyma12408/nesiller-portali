using System.Security.Claims;

namespace Nesiller.Models;

public static class PanelAccess
{
    public const string ClaimType = "nesiller:panel";
    public const string Staff = "Staff";
    public const string Roles = "Admin,Editor,Instructor,Staff";
    public static readonly (string Key, string Label)[] Modules =
    [
        ("egitim", "Eğitimler"), ("kaynak", "Kaynaklar"), ("proje", "Projeler"),
        ("duyuru", "Haberler ve Fırsatlar"), ("medya", "Medya"), ("site", "Site görünümü"),
        ("basvurular", "Başvurular"), ("mesajlar", "İletişim mesajları"), ("raporlar", "Raporlar")
    ];
    public static readonly (string Key, string Label)[] Operations =
    [
        ("view", "Görüntüle"), ("edit", "Ekle ve düzenle"), ("publish", "Yayımla ve yayından kaldır"),
        ("archive", "Arşivle ve geri al"), ("export", "Dışa aktar")
    ];

    public static bool Supports(string module, string operation) => operation == "view" || module switch
    {
        "egitim" or "kaynak" or "proje" or "duyuru" => operation is "edit" or "publish" or "archive",
        "medya" => operation is "edit" or "archive",
        "site" or "basvurular" or "mesajlar" => operation == "edit",
        "raporlar" => operation == "export",
        _ => false
    };

    public static bool Allows(ClaimsPrincipal user, string module, string operation = "view") =>
        module == "panel"
            ? user.IsInRole("Admin") || user.IsInRole("Editor") || user.IsInRole("Instructor") || user.IsInRole(Staff)
            : user.IsInRole("Admin") || (user.IsInRole(Staff)
                ? user.HasClaim(ClaimType, module + ":view") &&
                    (operation == "view" || user.HasClaim(ClaimType, module + ":" + operation))
                : user.IsInRole("Editor") && module != "raporlar" ||
                    user.IsInRole("Instructor") && (module is "egitim" or "kaynak" or "medya") &&
                    (operation is "view" or "edit"));
}
