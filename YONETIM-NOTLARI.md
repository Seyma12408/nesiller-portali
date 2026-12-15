# Nesiller yönetim paneli

## Mevcut yapı

- ASP.NET Core MVC ve Razor ile portal ve yönetim ekranları aynı uygulamada, ayrı yerleşimlerle çalışır. Yönetim işlemleri MVC eylemlerine gönderilir.
- ASP.NET Core Identity kimlik doğrulamasını sağlar. Yönetim rolleri Admin, Editor ve Instructor. Rolü olmayan hesap öğrenci alanını kullanır.
- EF Core ve PostgreSQL'de içerik türü, anahtarı, yayın durumu ve JSON gövdesi Content tablosunda saklanır. Katılım, ders ilerlemesi, kayıtlı kaynaklar, başvurular, iletişim mesajları ve yönetim işlemleri ayrı tablolardadır.
- Temel adresler: /yonetim, /yonetim/egitim, /yonetim/kaynak, /yonetim/proje, /yonetim/duyuru, /yonetim/kullanicilar, /yonetim/site, /yonetim/medya, /yonetim/aktivite ve /panelim.
- Mevcut kapsam: eğitim ve ders içerikleri, taslak/yayın/arşiv akışı, medya yükleme, başvuru durumları, temel görünüm ayarları, kullanıcı oluşturma ve rol yönetimi.

## Bu paket

- Seher'in Panelim ve yerel Docker dosyaları dahil.
- /yonetim/raporlar sayfası tarih ve eğitim filtresiyle yayımlanmış eğitimlerin kayıt ve tamamlanma sayılarını PostgreSQL'den okur. Yalnızca Admin erişebilir. CSV çıktısı aynı filtreleri kullanır. Tarih filtresi kayıt tarihine, tamamlanma ise güncel ders ilerlemesine dayanır.
- Rapor mevcut tabloları kullanır ve yeni migration gerektirmez.

## Sonraki geliştirme sırası

1. Eğitmen–eğitim ataması ve kayıt seviyesinde izinler. Mevcut Instructor rolü atama bazında sınırlandırılmıyor. Kullanıcıya özel eğitim yetkileri için ayrı atama ilişkisi ve backend erişim testleri gerekli.
2. Öğrenci ayrıntısı, yönetici notları ve ilerleme işlemleri. Var olan kayıt ve ilerleme tabloları kullanılabilir. Profil ve notlar için ayrı modeller gerekli.
3. Merkezi kategoriler, sıralanabilir dersler ve planlı yayın. Mevcut JSON kayıtları ve ders numarasıyla tutulan ilerleme korunarak geçiş tasarlanmalı.
4. Sayfa yönetimi, hedefli bildirimler, destek talebi iş akışı ve gelişmiş medya ilişkileri. Mesaj ve medya alanları bu kapsamın temelini içeriyor.
5. Sınav, sertifika ve ödeme mevcut kapsamda bulunmuyor. Bunların yönetim ekranları ilgili öğrenci akışları ve veri modelleriyle birlikte ele alınmalı.

## Yönetim paneli yenilemesi

- Sol menü masaüstünde kapanır ve tercih hatırlanır. Mobilde menü üst çubuktan açılır. Masaüstünde içerik alanı yan menüden bağımsız kayar.
- Çoklu yönetici, seçilebilir personel izinleri, kişisel parola değişimi ve yönetici doğrulamalı hesap parolası sıfırlama eklendi.
- İçerik arşivi, taslağa geri alma, bağlantı kontrolüyle kalıcı silme, işlem günlüğü filtreleri ve CSV sütun eşleşmesi eklendi.
- İletişim kutusunda okundu ve arşiv durumları yönetilebilir. SMTP yanıt akışı bu paket kapsamında yoktur.
- Etkinlik ve gönüllülük başvurusu mevcut son tarih ve yayın durumuyla çalışır. Derneğin resmî logo adresi yayın ortamında ayrıca girilmelidir.
