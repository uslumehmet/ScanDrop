using System.Windows;
using ScanDrop.Core;

namespace ScanDrop;

/// <summary>Penceredeki sabit yazılar. XAML bunlara "T.Ad" anahtarıyla bağlıdır, dil değişince kendiliğinden yenilenir.</summary>
internal static class Texts
{
    public static void Apply()
    {
        var texts = Application.Current.Resources;
        texts["T.DigerDil"] = Lang.T("English", "Türkçe");
        texts["T.KarekodAdi"] = Lang.T("Bağlantı karekodu", "Connection QR code");
        texts["T.DigerAg"] = Lang.T("Diğer ağı kullan", "Use the other network");
        texts["T.Baglanamiyor"] = Lang.T("Telefon bağlanamıyor mu?", "Phone can't connect?");
        texts["T.GeriDon"] = Lang.T("Geri dön", "Go back");
        texts["T.KarekodYenile"] = Lang.T("Karekodu yenile", "New QR code");
        texts["T.KarekodYenileIpucu"] = Lang.T("Eski karekod geçersiz olur, bağlı telefon çıkarılır.", "The old QR code stops working and the connected phone is signed out.");
        texts["T.KarekodGoster"] = Lang.T("Karekodu göster", "Show QR code");
        texts["T.BirakAciklama"] = Lang.T("Ya da Ctrl+V ile yapıştır. Telefondaki sayfada görünürler.", "Or paste with Ctrl+V. They show up on the phone page.");
        texts["T.DosyaSec"] = Lang.T("Dosya seç", "Choose files");
        texts["T.MetinAdi"] = Lang.T("Telefona gidecek metin ya da bağlantı", "Text or link to send to the phone");
        texts["T.MetinYeri"] = Lang.T("Metin ya da bağlantı yaz", "Type text or a link");
        texts["T.TelefonaGonder"] = Lang.T("Telefona gönder", "Send to phone");
        texts["T.ListeBos"] = Lang.T("Gelen ve giden dosyalar burada sıralanır.", "Received and sent files are listed here.");
        texts["T.HepsiniIndir"] = Lang.T("Hepsini indir", "Download all");
        texts["T.ListeyiTemizle"] = Lang.T("Listeyi temizle", "Clear list");
        texts["T.ListeyiTemizleIpucu"] = Lang.T("Dosyaları silmez, yalnızca listeden kaldırır. İndirmediğin dosyalar listede kalır.", "Does not delete any files, only takes them off the list. Files you haven't downloaded stay on the list.");
        texts["T.Indir"] = Lang.T("İndir", "Download");
        texts["T.KlasordeGoster"] = Lang.T("Klasörde göster", "Show in folder");
        texts["T.Ac"] = Lang.T("Aç", "Open");
        texts["T.Kopyala"] = Lang.T("Kopyala", "Copy");
        texts["T.KlasoruAc"] = Lang.T("Klasörü aç", "Open folder");
        texts["T.KlasorDegistir"] = Lang.T("Kayıt yerini değiştir", "Change save location");
        texts["T.KlasorDegistirIpucu"] = Lang.T("Telefondan gelen dosyaların indirileceği klasörü seçer.", "Chooses the folder where files from the phone are saved.");
    }
}
