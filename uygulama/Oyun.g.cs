using System.Reflection;
[assembly: AssemblyTitle(@"Papers, Please Türkçe Yama")] [assembly: AssemblyProduct(@"Papers, Please Türkçe Yama")] [assembly: AssemblyCompany("Vechiron")]
[assembly: AssemblyVersion("1.1.0.0")] [assembly: AssemblyInformationalVersion("1.1.0")]
namespace TurkceYama { static class Oyun {
  public const string AD = @"Papers, Please", ALT_BASLIK = @"Oyunun Türkçesini onarır", STEAM_NO = @"239030", STEAM_KLASORU = @"PapersPlease", KLASOR_TARIFI = @"içinde PapersPlease.exe olan",
    KUR_SURESI = @"Birkaç saniye sürer. Bu sırada oyunu açmayın.", BILGI = @"Oyunun kendi Türkçesinde İ ve ı harfleri eksik; yama onları yazı tiplerine ekler, yazım hatalarını düzeltir. Steam oyunun dosyalarını yenilerse yama gidebilir: bu pencereyi yeniden açıp Kur'a basın.", GIRIS = @"pencere-kur.mjs",
    NE = @"Yama", NEYI = @"Yamayı", NE_KUCUK = @"yama", DONECEK = @"oyunun kendi Türkçesi geri gelecek.", DONUYOR = @"Oyunun kendi Türkçesi geri konuyor.";
  public static readonly string[] ISARET = { @"PapersPlease.exe" };
} }
