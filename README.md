# ScanDrop

**Türkçe** | [English](README.en.md)

Telefonla bilgisayar arasında kablosuz dosya, fotoğraf ve metin aktaran küçük bir Windows uygulaması. **Telefona uygulama kurulmaz:** ekrandaki karekodu okutursunuz, açılan sayfadan gönderip alırsınız. iPhone ve Android içindir.

**[ScanDrop.exe'yi indir](https://github.com/uslumehmet/ScanDrop/releases/latest/download/ScanDrop.exe)** · Windows 10 / 11 · Kurulum gerekmez

![Bilgisayardaki pencere ve telefondaki sayfa](docs/ekran-goruntusu.png)

## Neler yapabiliyor?

- Telefondan bilgisayara fotoğraf, video, belge ve metin gönderme
- Bilgisayardan telefona dosya, klasör ve metin gönderme; Ctrl+V ile ekran görüntüsü yapıştırma
- Gelenleri tek tek ya da **Hepsini indir** ile topluca alma
- iPhone'da fotoğraf ve videoları doğrudan galeriye, belgeleri Dosyalar'a kaydetme
- **Listeyi temizle** ile listeyi boşaltma (dosyalar silinmez)
- Türkçe ve İngilizce arayüz

## Kullanım

1. Exe'yi indirip çift tıklayın. Windows ağ izni sorarsa **İzin ver** deyin.
2. Telefonunuzun kamerasıyla karekodu okutun. İki cihaz da aynı ağda olmalı; Wi-Fi yoksa telefonunuzun internetini bilgisayara paylaştırabilirsiniz.
3. Telefondan göndermek için sayfadaki düğmeleri kullanın. Gelenler pencerede listelenir, **İndir** deyince İndirilenler klasörüne kaydedilir. Klasörü **Kayıt yerini değiştir** ile seçebilirsiniz.
4. Bilgisayardan göndermek için dosyayı ya da klasörü pencereye bırakın. Telefondaki sayfada görünür.

Telefon bağlanamıyorsa pencerede **Telefon bağlanamıyor mu?** yazısına basın.

İlk açılışta Windows "Windows bilgisayarınızı korudu" uyarısı gösterebilir. Uygulama imzalı olmadığı için çıkan bu uyarıyı **Ek bilgi → Yine de çalıştır** ile geçebilirsiniz.

## iPhone'da neden bir GitHub sayfası açılıyor?

iPhone, bir web sayfasının kaydetme menüsünü açmasına yalnızca güvenli (https) adreslerde izin verir. Bilgisayarınızın yerel adresi https olmadığı için **Galeriye kaydet** ve **Dosyalar'a kaydet** düğmeleri kısa süreliğine [uslumehmet.github.io/ScanDrop](https://uslumehmet.github.io/ScanDrop/) sayfasını açar.

Dosyalar bu sayfaya telefonun içinde geçer, internete yüklenmez. Sayfanın kodu [yardimci-sayfa](yardimci-sayfa/index.html) klasöründedir. Telefonda internet yoksa resimler tek tek kaydedilebilir, belgeler **İndir** ile iner.

## Güvenlik

- Dosyalar internete çıkmaz, doğrudan iki cihaz arasında gider
- Karekodun içinde her açılışta değişen gizli bir kod vardır, kodu bilmeyen sayfaya giremez. **Karekodu yenile** bağlı telefonları çıkarır
- Aynı adlı dosyanın üstüne yazılmaz, yarım kalan dosya silinir
- İndirmediğiniz dosya programı kapatınca kaybolmaz, yeniden açınca listede durur
- Aktarım yerel ağda şifresizdir (HTTP). Tanımadığınız kişilerin olduğu bir Wi-Fi'da kimlik, şifre gibi özel şeyler göndermeyin

## Geliştirme

C# ve .NET 10 (WPF ve Kestrel) ile yazıldı. Kodu derlemek için [.NET 10 SDK](https://dotnet.microsoft.com/download) gerekir. Uygulamayı kullanmak için gerekmez.

```
dotnet run --project src/ScanDrop -- --yerel
dotnet test
dotnet publish src/ScanDrop -p:PublishProfile=tek-dosya -o publish
```

`--yerel` programı ağa açmadan, yalnızca bu bilgisayardan denemek içindir.

- `src/ScanDrop`: pencere
- `src/ScanDrop.Core`: sunucu, kurallar ve telefonda açılan sayfa (`Web`)
- `yardimci-sayfa`: iPhone'da kaydetme menüsünü açan sayfa. `gh-pages` dalından yayınlanır, adresi `AppInfo.HelperPage` içindedir
- `tests`: birim testleri

Karekod çizimi için [QRCoder](https://github.com/codebude/QRCoder) kullanılır.

## Lisans

[MIT](LICENSE)
