# Nesillerin Eğitimi ve Farkındalık Derneği Portalı

ASP.NET Core MVC, ASP.NET Core Identity ve PostgreSQL ile hazırlanmış yerel geliştirme sürümü.

## Windows'ta açma

.NET 10 SDK veya ASP.NET Core 10 Runtime ve erişilebilir bir PostgreSQL sunucusu gerekir. pgAdmin sadece PostgreSQL'i yönetmek için kullanılır. PostgreSQL'i Windows'ta yerel çalıştırıyorsanız aşağıdaki ayarlar uygundur.

1. pgAdmin'de sunucuya bağlanın. **Login/Group Roles → Create** üzerinden `nesiller_app` kullanıcısını oluşturun, bir parola belirleyin ve **Can login** seçeneğini açın.
2. **Databases → Create → Database** üzerinden `nesiller_portal` veritabanını oluşturun. **Owner** olarak `nesiller_app` seçin. Canlı ortamda şirketin verdiği ayrı veritabanı ve kullanıcıyı kullanın.
3. ZIP'i ayıklayın. VS Code'da `Calistir` klasörünü açın ve PowerShell terminalinden aşağıdaki komutları çalıştırın.

```powershell
$pgPassword = [System.Net.NetworkCredential]::new("", (Read-Host "PostgreSQL parolası" -AsSecureString)).Password
$quotedPassword = '"' + $pgPassword.Replace('"', '""') + '"'
$env:ConnectionStrings__Portal = "Host=localhost;Port=5432;Database=nesiller_portal;Username=nesiller_app;Password=$quotedPassword"
Remove-Variable pgPassword, quotedPassword
dotnet .\Nesiller.dll --urls http://localhost:5080
```

Portunuz veya veritabanı bilgileriniz farklıysa bağlantı satırını güncelleyin. Bağlantı ayarı bu PowerShell oturumuna aittir. Uygulama ilk açılışta mevcut veritabanına tabloları ekler. `Now listening on` satırını gördüğünüzde [localhost:5080](http://localhost:5080) adresine gidin.

Kaynak kodla çalışmak için **SDK** ile `Nesiller` klasörünü açın. Aynı bağlantı ayarından sonra `dotnet run --urls http://localhost:5080` komutunu kullanın. Bu yol ilk seferde NuGet paketlerini indirir. `Calistir` klasöründe bu indirme adımı yoktur.

## İlk yönetici

Uygulamayı Ctrl+C ile durdurun. Aynı PowerShell terminalinde aşağıdaki komutları çalıştırın. Yönetici için henüz kayıt açılmamış bir e-posta ve en az 12 karakterli, büyük harf, küçük harf ve rakam içeren bir parola kullanın.

```powershell
$env:Portal__AdminEmail = Read-Host "Yönetici e-postası"
$env:Portal__AdminPassword = [System.Net.NetworkCredential]::new("", (Read-Host "Yönetici parolası" -AsSecureString)).Password
try {
    dotnet .\Nesiller.dll --urls http://localhost:5080
} finally {
    Remove-Item Env:Portal__AdminPassword -ErrorAction SilentlyContinue
    Remove-Item Env:Portal__AdminEmail -ErrorAction SilentlyContinue
}
```

Yönetici hesabı ilk kurulumda oluşturulur ve PostgreSQL veritabanında saklanır. [Yönetim paneline](http://localhost:5080/yonetim) girip bu hesapla oturum açın. Sonraki çalıştırmalarda ilk başlatma komutu yeterlidir. Önceki v3 sürümünün SQLite verisi PostgreSQL’e otomatik taşınmaz. V3’te kayıt oluşturduysanız eski klasörü ve `App_Data/portal.db` dosyasını saklayın.

## İlk içerikleri yerleştirme

1. **Medya** ekranında yayıma uygun fotoğraf, PDF, MP4 veya VTT dosyası yükleyin. Verilen bağlantıyı kopyalayın. 50 MB üzerindeki videolarda uygun bir HTTPS MP4 bağlantısı kullanın.
2. **Eğitimler** bölümünde örnek bir eğitimi düzenleyin veya yenisini oluşturun. Kapak, konu, hedef kitle, ders modülü, video, materyal ve altyazı bağlantılarını ekleyin.
3. **Kaynaklar** bölümünde dosyayı ekleyip ilgili projeyi seçin. Aynı kayıt kaynak kütüphanesinde ve proje çıktılarında görünür.
4. **Haberler ve Fırsatlar** bölümünde son başvuru tarihi olan bir gönüllülük veya etkinlik yayımlayın. Ayrı bir öğrenci hesabıyla başvurun. Yönetim panelindeki **Başvurular** ekranından durumu değiştirin. Sonucu öğrenci hesabında **Panelim → Başvurularım** altında kontrol edin.
5. **Kullanıcılar** bölümünde yönetici, mevcut bir hesaba editör veya eğitmen rolü verebilir. Eğitmen eğitim ve kaynak taslakları hazırlayabilir. Editör bunları yayımlayabilir ve başvuruları yönetebilir.

İletişim formu kayıtları yönetim panelinde **İletişim Mesajları** altında görünür. İletişim adresi `Portal__ContactEmail` ortam değişkeniyle ayarlanabilir. Öğrenci ilerlemesi ve kaydedilmiş kaynaklar giriş yapılan hesapta saklanır. Misafir ders tamamlama geçmişi tarayıcıda tutulur.

## Gerçek içerik ve yayın

Başlangıçta üç eğitim, dokuz Türkçe seslendirmeli ve altyazılı ders, dokuz çalışma sayfası ve üç bağımsız PDF rehberi gelir. Görsellerin kaynakları /icerik-kaynaklari sayfasındadır. Proje planları ve atölye programı örnektir. Dernek onaylı logo, kurumsal bilgiler ve varsa fon desteği ibaresi canlıya geçerken eklenir.

Sunucuya geçerken uygulama klasörü, veritabanı ve yayın ayarlarını bu projeye ayırın. PostgreSQL veritabanını ve yüklenen `wwwroot/media/icerik-*` dosyalarını güncellemeler sırasında koruyun ve yedekleyin. Sunucuya veri taşınmadan önce HTTPS, dosya izinleri, yedekten geri dönüş ve mobil tarayıcı kontrollerini tamamlayın. E-posta doğrulama ve parola sıfırlama özelliğini SMTP ayarlarıyla etkinleştirebilirsiniz.

## v5'ten v6'ya geçiş

Eski sunucuyu Ctrl+C ile durdurun. Yeni ZIP'i ayrı bir klasöre ayıklayın. Daha önce medya yüklediyseniz eski `Calistir/wwwroot/media` klasöründeki `icerik-*` dosyalarını yeni klasördeki aynı konuma kopyalayın. Başka bir özel dosya yükleme yolu kullandıysanız o dosyaları da taşıyın.

Yeni `Calistir` klasöründen önceki PostgreSQL bağlantı ayarıyla uygulamayı başlatın. İlk açılışta İşlem Günlüğü tablosu eklenir. Aynı veritabanını kullandığınızda mevcut yönetici hesabınızla giriş yapabilirsiniz.

Yönetim panelinde **Genel Bakış**, içerik araması, yayın ve başvuru durum filtreleri, **Hızlı işlem**, kullanıcı yetkileri ve **İşlem Günlüğü** bulunur. Günlük, bu sürümden itibaren kaydedilen içerik, başvuru durumu ve rol değişikliklerini gösterir.

## v7 içerik ve kayıt akışı

Yeni ZIP'i ayrı bir klasöre çıkarın ve aynı PostgreSQL veritabanıyla başlatın. Portal, önceki sürümden kalan ve panelde değiştirilmemiş örnek kayıtları günceller. Düzenlenen içerikler ve hesaplar PostgreSQL'de korunur. Eski pakette panelden yüklediğiniz `Calistir/wwwroot/media/icerik-*` dosyalarını yeni pakette aynı konuma kopyalayın.

Kapsayıcı eğitimde **Eğitime kaydol** seçeneği var. Öğrenci giriş yaptıktan ve eğitime kaydolduktan sonra özel video, altyazı ve PDF bağlantılarını açabilir. Yönetim formunda erişimi değiştirebilirsiniz. Kayıt gerektiren yeni dersler için önce **Yönetim → Medya → Kayıt gerektiren ders için özel dosya** seçeneğiyle MP4, PDF ve VTT dosyalarını yükleyin. Kopyaladığınız bağlantıları ders alanlarına girin. `Calistir/OzelMedya` klasörünü yedekleyin ve sonraki güncellemelerde özel yüklemeler olan `icerik-*` dosyalarını taşıyın. Bu klasörü statik yayın alanına eklemeyin.

## E-posta doğrulama ve parola sıfırlama

Özellik başlangıçta kapalıdır. Açıkken hesap girişinde doğrulanmış e-posta gerekir. İlk yönetici hesabı dahil mevcut hesaplar, giriş ekranındaki **Doğrulama bağlantısı iste** ile bağlantı alabilir. SMTP erişimi ve portalın gerçek adresi hazır olduğunda şu ortam ayarlarını uygulama hizmetinde tanımlayın.

| Ayar | Değer |
|---|---|
| `Mail__Enabled` | `true` |
| `Mail__PublicBaseUrl` | Portalın HTTPS ana adresi. Yerel testte örneğin `http://localhost:5080`. |
| `Mail__From` | SMTP hesabının onaylı gönderici adresi |
| `Mail__Host`, `Mail__Port` | SMTP sunucusu ve STARTTLS portu. Varsayılan port 587. |
| `Mail__User`, `Mail__Password` | SMTP kimlik bilgileri |
| `Mail__EnableSsl` | STARTTLS için `true` (varsayılan) |

SMTP kullanmadan yerelde denemek için uygulamayı yalnızca localhost'ta `ASPNETCORE_ENVIRONMENT=Development`, `Mail__Enabled=true`, `Mail__LocalOutbox=true`, `Mail__PublicBaseUrl=http://localhost:5080` ve örnek bir `Mail__From` ile başlatın. Test e-postaları `Calistir/App_Data/MailOutbox` klasöründe .eml olarak oluşturulur. Bu klasörü paylaşmayın. Canlı yayın günlüklerinde e-posta doğrulama ve sıfırlama bağlantılarının sorgu parametrelerini saklamayın.

## GitHub üzerinden ekip çalışması

Kaynak kod, PostgreSQL migration'ları ve eğitim materyalleri depoda bulunur. Her geliştirici kendi yerel PostgreSQL veritabanını kullanır. Bağlantı bilgileri README'nin Windows bölümünde anlatıldığı gibi PowerShell oturumuna girilir. Yerel çalışma için ASP.NET Core uygulamasını proje kökünden başlatın.

```powershell
dotnet restore
dotnet run --urls http://localhost:5080
```

Yeni işler için `main` üzerinden dal açın, değişikliği küçük commit'lere bölün ve bir pull request açın. PostgreSQL parolasını, yönetici parolasını, SMTP kimlik bilgilerini ve gerçek öğrenci başvurularını depoya eklemeyin.

| Öncelik | Seher'in üstlenebileceği iş | Bittiğini nasıl doğrularız? |
|---|---|---|
| 1 | Mobil görünüm ve erişilebilirlik | Telefon genişliğinde menü, eğitim kartları, video, altyazı ve başvuru formu çalışır. Klavyeyle gezinme ve form hata mesajları kontrol edilir. |
| 2 | Dernek ve iletişim bilgileri | Onaylanan logo, iletişim ve varsa AB görünürlük metni ilgili sayfalarda görünür. Örnek duyuruların durumu dernekle netleşir. |
| 3 | Test yayını ve SMTP | Şirketin verdiği ayarlarla test adresinde giriş, kayıtlı eğitime erişim ve PDF indirme doğrulanır. Test hesabına doğrulama ve parola sıfırlama e-postası ulaşır. |

İlk ortak kontrol için bir eğitimi **Yönetim** ekranında düzenleyin, bir öğrenci hesabıyla kapsayıcı eğitime kaydolun, videoyu altyazıyla oynatın ve PDF'yi açın.

## v8 yönetim ve tasarımlar

Ana sayfa, eğitim kataloğu, video izleme, kaynak kütüphanesi ve proje çıktıları referans düzenine göre güncellendi. Eğitim fotoğrafları ve ders materyalleri aynı dosyalardan yüklenir.

- **Yönetim → Site Görünümü** üzerinden logo bağlantısını, site adını, ana başlığı, alt başlığı, alt bilgi metnini ve ana sayfada gösterilen bölümleri düzenleyin.
- Eğitim, kaynak, proje ve duyuru listesinden kayıtları ekleyin, güncelleyin veya arşive taşıyın. Arşivlenen bir kaydı **Arşivlendi** filtresinde bulabilirsiniz. **Taslağa al** işlemi kaydı tekrar düzenlenebilir yapar. Yayımlamak için yayın durumunu tekrar seçin.
- **Medya** ekranında PDF ve diğer yüklemeler listelenir. Bir içeriğin kullandığı dosyanın bağlantısını değiştirmeden orijinal dosyayı arşivleyemezsiniz. Arşivlenen dosyalar geri alınabilir.
- **Kullanıcılar ve Yetkiler** üzerinden öğrenci, editör ve eğitmen oluşturabilir, rollerini değiştirebilir veya hesapları askıya alabilirsiniz. Askıya alınan hesapların aktif oturumları iptal edilir.
- Ders düzenleme ekranından ders ekleyebilir veya ilerleme kayıtlarının sırasını bozmayan dersleri kaldırabilirsiniz.

v7'den yükseltmek için aynı PostgreSQL veritabanına bağlanın. Eski çalıştırma klasöründen kişisel medya yüklemelerini, varsa `App_Data/MediaArchive` arşivini ve özel ders yüklemelerini yeni klasörde eşdeğer konuma kopyalayın. İçerik, kullanıcı hesabı ve yönetim ayarı veritabanında tutulur.

## Yerel Docker ile açma (5081)

Docker Desktop çalışırken bu klasörde PowerShell açın. İlk kurulumda ayrı bir Docker PostgreSQL veritabanı oluşturulur. Daha önce bu Docker veritabanını başlattıysanız aynı veritabanı parolasını kullanın. Bağlantı biçimiyle uyumluluk için yerel Docker veritabanı parolasında harf ve rakam kullanın.

```powershell
$env:NESILLER_DB_PASSWORD = [System.Net.NetworkCredential]::new('', (Read-Host 'Docker PostgreSQL parolası' -AsSecureString)).Password
$env:NESILLER_ADMIN_EMAIL = Read-Host 'İlk yönetici e-postası'
$env:NESILLER_ADMIN_PASSWORD = [System.Net.NetworkCredential]::new('', (Read-Host 'İlk yönetici parolası' -AsSecureString)).Password
docker compose -f compose.local.yaml up --build
```

[Portal](http://localhost:5081) · [Yönetim](http://localhost:5081/yonetim) · [Eğitim katılım raporu](http://localhost:5081/yonetim/raporlar)

Docker kullanmadan kaynak kodu çalıştırmak için mevcut PostgreSQL bağlantısını yukarıdaki Windows adımlarında ayarlayıp `dotnet run --urls http://localhost:5081` çalıştırın. Aynı portta Docker çalışıyorsa 5080'i kullanın.

## Yönetim paneli güncellemesi

- **Yönetim girişi:** /yonetim/giris. Yetkili hesaplar girişten sonra Yönetim Paneli'ne yönlendirilir. Portal üst menüsünden de panele geçilebilir.
- **Yetkiler:** /yonetim/kullanicilar → Yeni kullanıcı. Yönetici rolü tam yetkilidir. Modül bazında erişim için **Yetkili personel** rolünü seçip ilgili satırdaki **Yetkileri düzenle** düğmesini kullanın. Bir işlem izni, modülün görüntüleme iznini de açar. Mevcut Editör ve Eğitmen rolleri eski davranışlarını sürdürür. Yönetici hesaplarını düşürme ve askıya alma işlemleri engellidir.
- **Parolalar:** Yönetim menüsünde **Şifremi değiştir**. Öğrenci için **Profilim**. Yönetici, kullanıcı listesindeki **Parola sıfırla** işlemiyle kendi parolasını tekrar doğrulayıp hedef hesap için yeni parola belirleyebilir.
- **Arşiv:** İçerik → İçerik Arşivi. Geri alınan kayıt taslağa döner. Kalıcı silme, bağlantılı kayıt bulunmayan arşiv içeriğinde yönetici onayı gerektirir. Medya arşivine Medya ekranından gidilir.
- **Başvurular:** Haberler ve Fırsatlar → Etkinlik veya Gönüllülük türü + geçerli son başvuru tarihi + Yayımlandı. Öğrenci başvuru durumunu Panelim'de, ekip Katılım → Başvurular'da görür.
- **Logo:** Site Görünümü'ne derneğin doğrudan HTTPS görsel URL'sini veya Medya'dan yüklenen logo bağlantısını girin. Kayıtlı adresi aynı ekrandan açıp kontrol edebilirsiniz. Görsel yüklenemezse portalın kitap işareti gösterilir.
- **Rapor ve günlük:** Raporun CSV çıktısında Kayıt, Devam eden ve Tamamlayan sütunları bulunur. İşlem Günlüğü'nde kullanıcı, işlem türü ve tarih aralığı filtrelenebilir.

İletişim ekranında mesaj araması, okundu/okunmadı filtresi ve arşiv işlemleri vardır. Mevcut mesajlar korunur. Uygulama açılışta Yetkili personel rolünü ekler ve mesaj durumları için PostgreSQL migration'ını uygular. Bir veritabanını bu sürüme yükseltmeden önce yedeğini alın.
