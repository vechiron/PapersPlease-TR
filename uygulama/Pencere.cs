// PoE2 dışındaki oyunların Türkçe yama penceresi: tek exe, oyuna özgü her şey derlenirken gelen Oyun.g.cs'te
// (uygulama/oyunlar/<oyun>/oyun.json). Görünüş PoE2 penceresiyle aynı parçalardan: uygulama/Ortak.cs.
// İşi exe'nin içindeki kurulum aracı yapar: "arac.bin" (derle.mjs → yukYaz) geçici klasöre açılır, oradaki node.exe
// tools/<giriş> ile çalıştırılır; pencere "ADIM", "ILERLEME" ve son "JSON {…}" satırlarını okur. Geçici klasör
// pencere kapanınca silinir. Yönetici izni istemez, internete bağlanmaz.
// Kurulumu C# ile yazılmış oyunda node.exe yoktur (CEKIRDEK): exe kendisini "--arac <komut> --yuk <klasör>" ile yeniden
// çalıştırır, işi uygulama/oyunlar/<oyun>/Cekirdek.cs yapar ve aynı satırları yazar.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace TurkceYama {
  // Oyunun klasörü: kullanıcının seçtiği (kayıtlı) → exe'nin klasörü ve üstleri → Steam kütüphaneleri
  static class OyunYolu {
    static readonly string AYAR = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TurkceYama", Oyun.STEAM_NO + "-klasor.txt");
    public static bool OyunMu(string y) { return !string.IsNullOrEmpty(y) && Oyun.ISARET.All(d => File.Exists(Path.Combine(y, d))); }
    public static string Kayitli() { try { return File.Exists(AYAR) ? File.ReadAllText(AYAR, Encoding.UTF8).Trim() : null; } catch { return null; } }
    public static void Kaydet(string y) { try { Directory.CreateDirectory(Path.GetDirectoryName(AYAR)); File.WriteAllText(AYAR, y, Encoding.UTF8); } catch { } }
    public static string Yanindaki() {
      var d = Path.GetDirectoryName(Application.ExecutablePath);
      for (int i = 0; i < 4 && d != null; i++, d = Path.GetDirectoryName(d)) if (OyunMu(d)) return d;
      return null;
    }
    public static string Gog() { // GOG oyunlarını tek tek kaydeder: işaret dosyaları tutan klasör aranır
      foreach (var a in new[] { "SOFTWARE\\WOW6432Node\\GOG.com\\Games", "SOFTWARE\\GOG.com\\Games" }) {
        try {
          using (var k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(a)) if (k != null) foreach (var no in k.GetSubKeyNames())
            using (var o = k.OpenSubKey(no)) { var y = o == null ? null : o.GetValue("path") as string; if (OyunMu(y)) return Path.GetFullPath(y); }
        } catch { }
      }
      return null;
    }
    public static string Steam() {
      var kokler = new List<string>();
      foreach (var a in new[] { new[] { "HKEY_CURRENT_USER\\Software\\Valve\\Steam", "SteamPath" }, new[] { "HKEY_LOCAL_MACHINE\\SOFTWARE\\WOW6432Node\\Valve\\Steam", "InstallPath" } }) {
        try { var s = Microsoft.Win32.Registry.GetValue(a[0], a[1], null) as string; if (!string.IsNullOrEmpty(s)) kokler.Add(s); } catch { }
      }
      var kutuphaneler = new List<string>();
      foreach (var k in kokler) {
        kutuphaneler.Add(k);
        try {
          var vdf = Path.Combine(k, "steamapps", "libraryfolders.vdf");
          if (File.Exists(vdf)) foreach (Match m in Regex.Matches(File.ReadAllText(vdf), "\"path\"\\s+\"([^\"]+)\"")) kutuphaneler.Add(m.Groups[1].Value.Replace("\\\\", "\\"));
        } catch { }
      }
      foreach (var k in kutuphaneler) {
        try {
          var adlar = new List<string>(); var acf = Path.Combine(k, "steamapps", "appmanifest_" + Oyun.STEAM_NO + ".acf");
          if (File.Exists(acf)) { var m = Regex.Match(File.ReadAllText(acf), "\"installdir\"\\s+\"([^\"]+)\""); if (m.Success) adlar.Add(m.Groups[1].Value); }
          adlar.Add(Oyun.STEAM_KLASORU);
          foreach (var ad in adlar) { var y = Path.GetFullPath(Path.Combine(k, "steamapps", "common", ad)); if (OyunMu(y)) return y; }
        } catch { }
      }
      return null;
    }
  }

  // Gömülü kurulum aracı: gzip([ad uzunluğu u16][ad UTF-8][boyut i64][veri] … [0 u16][kayıt sayısı u32])
  static class Yuk {
    const string ONEK = "TurkceYama-";
    static string klasor;
    public static string Klasor { get { if (klasor == null) { EskileriSil(); var k = Path.Combine(Path.GetTempPath(), ONEK + Oyun.STEAM_NO + "-" + Guid.NewGuid().ToString("N").Substring(0, 12)); Ac(k); klasor = k; } return klasor; } }
    public static void Ac(string hedef) {
      string kok = Path.GetFullPath(hedef).TrimEnd('\\') + "\\"; uint sayi = 0;
      using (var s = Sanat.Akis("arac.bin")) using (var gz = new GZipStream(s, CompressionMode.Decompress)) using (var r = new BinaryReader(gz, Encoding.UTF8)) {
        for (int n; (n = r.ReadUInt16()) != 0; sayi++) {
          string ad = Encoding.UTF8.GetString(r.ReadBytes(n)); long kalan = r.ReadInt64();
          string yol = Path.GetFullPath(Path.Combine(kok, ad.Replace('/', '\\')));
          if (ad.Contains(":") || !yol.StartsWith(kok, StringComparison.OrdinalIgnoreCase)) throw new Exception("programın içinde geçersiz dosya adı: " + ad);
          Directory.CreateDirectory(Path.GetDirectoryName(yol));
          using (var f = new FileStream(yol, FileMode.CreateNew)) while (kalan > 0) {
            var b = r.ReadBytes((int)Math.Min(kalan, 1 << 20));
            if (b.Length == 0) throw new Exception("programın dosyası eksik inmiş, yeniden indirin");
            f.Write(b, 0, b.Length); kalan -= b.Length;
          }
        }
        if (r.ReadUInt32() != sayi) throw new Exception("programın dosyası eksik inmiş, yeniden indirin");
      }
    }
    public static void Sil() {
      for (int i = 0; klasor != null && i < 10 && Directory.Exists(klasor); i++) { try { Directory.Delete(klasor, true); } catch { Thread.Sleep(200); } }
    }
    // yarıda kapatılmış önceki çalışmalardan kalanlar: yalnızca bu programın düzenindeki, bir saatten eski klasörler
    static void EskileriSil() {
      try {
        foreach (var d in Directory.GetDirectories(Path.GetTempPath(), ONEK + Oyun.STEAM_NO + "-*"))
          if (File.Exists(Path.Combine(d, "node.exe")) && Directory.Exists(Path.Combine(d, "tools")) && Directory.GetCreationTimeUtc(d) < DateTime.UtcNow.AddHours(-1)) try { Directory.Delete(d, true); } catch { }
      } catch { }
    }
  }

  public class Pencere : Form {
    const int GEN = 860, YUK = 590, AFIS = 340, SERIT = 60, SOL = AFIS + 32, ICG = GEN - SOL - 32;
    const string IMZA = "Hazırlayan:";
    const float LOGO_X = 9, LOGO_H = 36;
    static readonly Rectangle DURUM = new Rectangle(SOL, 216, ICG, 90);
    const int KAY_COK = 54;
    int kay; float aciklamaBoy;
    public Bitmap Arka;
    readonly Dugme kurDugme = new Dugme("Kur", Dugme.Tur.Birincil), geriDugme = new Dugme("Kaldır", Dugme.Tur.Olagan),
      kapatDugme = new Dugme("Kapat", Dugme.Tur.Olagan), yenileDugme = new Dugme("↻ Yenile", Dugme.Tur.Bag), gozAtDugme = new Dugme("Göz At", Dugme.Tur.Olagan);
    readonly Kanal[] kanallar = {
      new Kanal("Kick", "kick.png", "https://kick.com/vechiron"),
      new Kanal("YouTube", "youtube.png", "https://www.youtube.com/@vechiron"),
      new Kanal("Discord", "discord.png", "https://discord.gg/pGhysmFGEE"),
    };
    readonly ToolTip ipucu = new ToolTip();
    readonly Gunluk gunluk = new Gunluk();
    readonly YolKutusu yolKutusu = new YolKutusu();
    string oyunYolu = "", yolKaynagi = "";
    float ilerBas, ilerSon, ilerSn = 1, ilerGoster; DateTime ilerZaman;
    static readonly string[] KURULAMAZ = { "yol", "yabanci", "taninmadi" }, KALDIRILAMAZ = { "yol", "yabanci", "taninmadi", "ozgun" };
    readonly System.Windows.Forms.Timer canlandir = new System.Windows.Forms.Timer { Interval = 33 };
    string durumYazi = "", aciklamaYazi = "", ayrintiYazi = ""; Color durumRenk = Renk.Soluk;
    bool calisiyor;
    Dictionary<string, object> sonDurum;
    // sınama: --resim <png> pencereyi ekran dışında açar, ilk durum gelince resmi kaydedip kapanır; --ornek <json> aracı koşmaz
    public static string ResimYolu, Ornek, ZorlaYol, EkArg = "";
    public static Size? ZorlaAlan;

    public Pencere() {
      Text = Oyun.AD + " — Türkçe Yama";
      FormBorderStyle = FormBorderStyle.FixedSingle; MaximizeBox = false;
      var alan = ZorlaAlan ?? Screen.FromPoint(Cursor.Position).WorkingArea.Size; var dis = SizeFromClientSize(new Size(GEN, YUK));
      Olcek.S = Math.Max(0.5f, Math.Min(1f, Math.Min((alan.Height - (dis.Height - YUK) - 8f) / YUK, (alan.Width - (dis.Width - GEN) - 8f) / GEN)));
      ClientSize = new Size(Olcek.F(GEN), Olcek.F(YUK));
      StartPosition = FormStartPosition.CenterScreen; BackColor = Renk.Panel;
      SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
      try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
      ArkaKur(); AltYerles();
      Yerles(yolKutusu, SOL, 148, ICG - 104, 34); Yerles(gozAtDugme, SOL + ICG - 96, 148, 96, 34); Yerles(yenileDugme, GEN - 32 - 90, 192, 90, 22);
      int dy = YUK - SERIT + 14, dw = 100, dh = 32;
      Yerles(kapatDugme, GEN - 20 - dw, dy, dw, dh); Yerles(kurDugme, GEN - 20 - 2 * dw - 10, dy, dw, dh); Yerles(geriDugme, GEN - 20 - 3 * dw - 20, dy, dw, dh);
      kurDugme.Click += delegate { Calistir("kur"); };
      geriDugme.Click += delegate {
        if (MessageBox.Show(this, Oyun.NE + " kaldırılacak, " + Oyun.DONECEK + " Devam edilsin mi?", Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes) Calistir("geri-al");
      };
      yenileDugme.Click += delegate { Calistir("durum"); };
      gozAtDugme.Click += delegate { GozAt(); }; yolKutusu.Click += delegate { GozAt(); };
      kapatDugme.Click += delegate { Close(); };
      Controls.AddRange(new Control[] { yolKutusu, gozAtDugme, yenileDugme, gunluk, geriDugme, kurDugme, kapatDugme });
      float kx = 20 + 24;
      using (var b = new Bitmap(1, 1)) using (var g = Graphics.FromImage(b)) using (var f = Sanat.Govde(12f)) kx += Cizim.Olc(g, IMZA, f).Width;
      using (var l = Sanat.Resim("vechiron.png")) if (l != null) kx += LOGO_X + LOGO_H * l.Width / l.Height;
      foreach (var k in kanallar) { int kw = k.Genislik(); Yerles(k, (int)kx, dy, kw, dh); kx += kw + 16; ipucu.SetToolTip(k, k.Adres); Controls.Add(k); }
      canlandir.Tick += delegate {
        double t = (DateTime.Now - ilerZaman).TotalSeconds, k = 1 - Math.Exp(-2.3 * t / Math.Max(0.1, ilerSn));
        ilerGoster = Math.Max(ilerGoster, ilerBas + (ilerSon - ilerBas) * (float)Math.Min(0.97, k)); Invalidate(DurumAlani());
      };
      Shown += delegate {
        YolBul();
        if (Ornek != null) { Yaz("▶ Durum kontrolü"); Bitti("durum", File.ReadAllText(Ornek, Encoding.UTF8), null); return; }
        Calistir("durum");
      };
      FormClosing += (s, e) => {
        if (calisiyor && MessageBox.Show(this, "İşlem sürüyor. Yarıda kesilirse " + Oyun.NE_KUCUK + " eksik kalabilir. Yine de kapatılsın mı?", Text, MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) e.Cancel = true;
      };
    }

    void AltYerles() { Yerles(gunluk, SOL, 418 + kay, ICG, YUK - SERIT - 12 - 418 - kay); }
    void Yerles(Control c, int x, int y, int w, int h) { c.Bounds = Olcek.Fiz(new Rectangle(x, y, w, h)); }
    Rectangle DurumAlani() { return Olcek.Fiz(new Rectangle(DURUM.X, DURUM.Y, DURUM.Width, DURUM.Height + kay + 8)); }

    // uzun mesajda alttakiler kay kadar iner
    void DurumOlc() {
      float boy;
      using (var b = new Bitmap(1, 1)) using (var g = Graphics.FromImage(b)) using (var f = Sanat.Govde(17f)) using (var f2 = Sanat.Govde(13f)) {
        Cizim.Hazirla(g);
        aciklamaBoy = Math.Min(70, g.MeasureString(aciklamaYazi, f, new SizeF(DURUM.Width, 1000), StringFormat.GenericTypographic).Height);
        boy = 38 + aciklamaBoy + (calisiyor ? 28 : ayrintiYazi == "" ? 0 : 4 + g.MeasureString(ayrintiYazi, f2, new SizeF(DURUM.Width, 1000), StringFormat.GenericTypographic).Height);
      }
      int yeni = Math.Max(0, Math.Min(KAY_COK, (int)Math.Ceiling(boy - DURUM.Height)));
      if (yeni == kay) { Invalidate(DurumAlani()); return; }
      kay = yeni; var eski = Arka; ArkaKur(); if (eski != null) eski.Dispose(); AltYerles(); Invalidate(true);
    }

    void ArkaKur() {
      Arka = new Bitmap(Olcek.F(GEN), Olcek.F(YUK), PixelFormat.Format32bppPArgb);
      using (var g = Graphics.FromImage(Arka)) {
        Cizim.Hazirla(g); g.ScaleTransform(Olcek.S, Olcek.S);
        using (var f = new LinearGradientBrush(new Rectangle(0, 0, GEN, YUK), Renk.Panel, Renk.PanelAlt, 90f)) g.FillRectangle(f, 0, 0, GEN, YUK);
        int ust = YUK - SERIT;
        using (var afis = Sanat.Resim("afis.png")) if (afis != null) g.DrawImage(afis, new RectangleF(0, 0, AFIS, ust), new RectangleF(0, 0, afis.Width, afis.Height), GraphicsUnit.Pixel);
        using (var f = new LinearGradientBrush(new Rectangle(AFIS, 0, 18, ust), Color.FromArgb(110, 0, 0, 0), Color.FromArgb(0, 0, 0, 0), 0f)) g.FillRectangle(f, AFIS, 0, 18, ust);
        using (var k = new Pen(Color.FromArgb(70, Renk.Altin))) g.DrawLine(k, AFIS - 0.5f, 0, AFIS - 0.5f, ust);

        // başlık: oyunun logosu + "TÜRKÇE YAMA"; geniş logoda yazı kalan yere sığacak kadar küçülür
        float bx = SOL;
        using (var logo = Sanat.Resim("logo.png")) if (logo != null) {
          float lh = 84, lw = logo.Width * lh / logo.Height; if (lw > 200) { lw = 200; lh = logo.Height * lw / logo.Width; }
          g.DrawImage(logo, SOL - 4, 14 + (92 - lh) / 2, lw, lh); bx += lw + 14;
        }
        float boy = 29f, w = 0;
        for (; boy > 16; boy -= 1) { using (var f = Sanat.Yazi("baslik.ttf", boy, FontStyle.Regular, "Georgia")) w = Cizim.Aralikli(g, "TÜRKÇE YAMA", f, null, 0, 0, 2f, true); if (w <= SOL + ICG - bx) break; }
        using (var f = Sanat.Yazi("baslik.ttf", boy, FontStyle.Regular, "Georgia")) {
          float by = 52 - boy * 0.62f;
          using (var golge = new SolidBrush(Color.FromArgb(160, 0, 0, 0))) Cizim.Aralikli(g, "TÜRKÇE YAMA", f, golge, bx + 1, by + 2, 2f, false);
          using (var b = new LinearGradientBrush(new RectangleF(bx, by, w, boy * 1.3f), Renk.AltinAcik, Renk.AltinKoyu, 90f)) Cizim.Aralikli(g, "TÜRKÇE YAMA", f, b, bx, by, 2f, false);
        }
        using (var f = Sanat.Govde(12f)) Cizim.Yaz(g, Oyun.ALT_BASLIK, f, Renk.Silik, bx + 1, 72);
        using (var k = new Pen(Renk.Cizgi)) g.DrawLine(k, SOL, 116.5f, SOL + ICG, 116.5f);

        using (var f = Sanat.Kalin(10.5f)) using (var b = new SolidBrush(Renk.AltinKoyu)) {
          Cizim.Aralikli(g, "OYUN KLASÖRÜ", f, b, SOL, 130, 1.8f, false);
          Cizim.Aralikli(g, "DURUM", f, b, SOL, 198, 1.8f, false);
          Cizim.Aralikli(g, "BİLGİ", f, b, SOL, 322 + kay, 1.8f, false);
        }
        using (var f = Sanat.Govde(12.5f)) Cizim.Yaz(g, Oyun.BILGI, f, Renk.Soluk, new RectangleF(SOL, 341 + kay, ICG, 72));

        using (var b = new SolidBrush(Renk.Serit)) g.FillRectangle(b, 0, ust, GEN, SERIT);
        using (var k = new Pen(Renk.Cizgi)) g.DrawLine(k, 0, ust + 0.5f, GEN, ust + 0.5f);
        using (var f = Sanat.Govde(12f)) {
          var o = Cizim.Olc(g, IMZA, f); Cizim.Yaz(g, IMZA, f, Renk.Silik, 20, ust + (SERIT - o.Height) / 2f);
          using (var l = Sanat.Resim("vechiron.png")) if (l != null) g.DrawImage(l, 20 + o.Width + LOGO_X, ust + (SERIT - LOGO_H) / 2f, LOGO_H * l.Width / l.Height, LOGO_H);
        }
      }
    }

    protected override void OnPaint(PaintEventArgs e) {
      var g = e.Graphics; g.DrawImage(Arka, e.ClipRectangle, e.ClipRectangle, GraphicsUnit.Pixel);
      Cizim.Hazirla(g); g.ScaleTransform(Olcek.S, Olcek.S);
      float x = DURUM.X, y = DURUM.Y;
      using (var b = new SolidBrush(durumRenk)) g.FillEllipse(b, x + 1, y + 11, 12, 12);
      using (var f = Sanat.Kalin(24f)) Cizim.Yaz(g, durumYazi, f, durumRenk, x + 22, y - 1);
      using (var f = Sanat.Govde(17f)) Cizim.Yaz(g, aciklamaYazi, f, Renk.Krem, new RectangleF(x, y + 38, DURUM.Width, aciklamaBoy + 1));
      if (!calisiyor) using (var f = Sanat.Govde(13f)) Cizim.Yaz(g, ayrintiYazi, f, Renk.Soluk, new RectangleF(x, y + 42 + aciklamaBoy, DURUM.Width, 60));
      else {
        float cy = y + 38 + aciklamaBoy + 14, cw = DURUM.Width - 64, w = cw * ilerGoster / 100f;
        using (var yol = Cizim.Yuvarlak(new RectangleF(x, cy, cw, 8), 4)) using (var b = new SolidBrush(Color.FromArgb(44, 36, 38))) g.FillPath(b, yol);
        if (w >= 8) using (var yol = Cizim.Yuvarlak(new RectangleF(x, cy, w, 8), 4)) using (var b = new LinearGradientBrush(new RectangleF(x, cy, w, 8), Renk.AltinKoyu, Renk.Altin, 0f)) g.FillPath(b, yol);
        using (var f = Sanat.Kalin(16f)) { string t = "%" + (int)Math.Floor(ilerGoster); var o = Cizim.Olc(g, t, f); Cizim.Yaz(g, t, f, Renk.AltinAcik, x + DURUM.Width - o.Width, cy + 4 - o.Height / 2f); }
      }
      if (yolKaynagi != "") using (var f = Sanat.Govde(12f)) { var o = Cizim.Olc(g, yolKaynagi, f); Cizim.Yaz(g, yolKaynagi, f, Renk.Silik, SOL + ICG - o.Width, 128); }
    }

    [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr hwnd, IntPtr hdc, uint bayrak);
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int deger, int boy);
    void Resim(string yol) {
      using (var b = new Bitmap(Width, Height)) using (var ic = new Bitmap(Width, Height)) {
        DrawToBitmap(ic, new Rectangle(0, 0, Width, Height));
        var ust = PointToScreen(Point.Empty); var alan = new Rectangle(ust.X - Left, ust.Y - Top, ClientSize.Width, ClientSize.Height);
        using (var g = Graphics.FromImage(b)) {
          var h = g.GetHdc(); bool oldu = PrintWindow(Handle, h, 2); g.ReleaseHdc(h);
          if (oldu) g.DrawImage(ic, alan, alan, GraphicsUnit.Pixel); else g.DrawImage(ic, 0, 0);
        }
        b.Save(yol);
      }
    }
    protected override void OnHandleCreated(EventArgs e) {
      base.OnHandleCreated(e); int bir = 1;
      try { if (DwmSetWindowAttribute(Handle, 20, ref bir, 4) != 0) DwmSetWindowAttribute(Handle, 19, ref bir, 4); } catch { }
    }

    void YolBul() {
      var k = OyunYolu.Kayitli();
      if (ZorlaYol != null) oyunYolu = ZorlaYol;
      else if (OyunYolu.OyunMu(k)) { oyunYolu = k; yolKaynagi = "Seçtiğiniz klasör"; }
      else { string ya = OyunYolu.Yanindaki(), st = ya == null ? OyunYolu.Steam() : null, go = ya == null && st == null ? OyunYolu.Gog() : null; oyunYolu = ya ?? st ?? go ?? ""; yolKaynagi = ya != null ? "Programın yanında bulundu" : st != null ? "Steam'de bulundu" : go != null ? "GOG'da bulundu" : ""; }
      YolGoster();
    }
    void YolGoster() { yolKutusu.Yol = oyunYolu; yolKutusu.Invalidate(); Invalidate(Olcek.Fiz(new Rectangle(SOL, 120, ICG, 26))); }
    void GozAt() {
      if (calisiyor) return;
      string secilen = KlasorSec.Sor(Handle, Oyun.AD + " klasörünü seçin (" + Oyun.KLASOR_TARIFI + ")", oyunYolu);
      if (secilen == null) return;
      oyunYolu = secilen.TrimEnd('\\', '/'); yolKaynagi = "Seçtiğiniz klasör";
      if (OyunYolu.OyunMu(oyunYolu)) OyunYolu.Kaydet(oyunYolu);
      YolGoster(); Yaz("Oyun klasörü: " + oyunYolu); Calistir("durum");
    }
    void Yaz(string s) { gunluk.Ekle(DateTime.Now.ToString("HH:mm:ss") + "  " + s); }
    void Durum(string yazi, Color renk, string aciklama, string ayrinti) { durumYazi = yazi; durumRenk = renk; aciklamaYazi = aciklama ?? ""; ayrintiYazi = ayrinti ?? ""; DurumOlc(); }

    void Durumla(bool mesgul) {
      calisiyor = mesgul;
      string d = sonDurum == null ? null : (string)sonDurum["durum"];
      bool dur = mesgul || oyunYolu == "" || d == null || OyunAcik(sonDurum);
      kurDugme.Ayarla(dur || KURULAMAZ.Contains(d)); geriDugme.Ayarla(dur || KALDIRILAMAZ.Contains(d)); yenileDugme.Ayarla(mesgul || oyunYolu == "");
      gozAtDugme.Ayarla(mesgul); yolKutusu.Ayarla(mesgul);
      if (mesgul) canlandir.Start(); else canlandir.Stop();
      UseWaitCursor = mesgul; DurumOlc();
    }
    static bool OyunAcik(Dictionary<string, object> r) { object o; var a = r != null && r.TryGetValue("oyunAcik", out o) ? o as ArrayList : null; return a != null && a.Count > 0; }

    void Calistir(string komut) {
      if (calisiyor) return;
      if (oyunYolu == "") {
        sonDurum = null; Durum("Oyun bulunamadı", Renk.Sari, "Göz At ile " + Oyun.AD + " oyununun kurulu olduğu klasörü seçin.", "Steam'de bulunamadı."); Durumla(false);
        if (ResimYolu != null) { Resim(ResimYolu); Close(); }
        return;
      }
      ilerBas = 0; ilerSon = komut == "durum" ? 90 : 10; ilerSn = 2; ilerZaman = DateTime.Now; ilerGoster = 0;
      if (komut == "durum") { Yaz("▶ Durum kontrolü"); Durum("Kontrol ediliyor …", Renk.Soluk, "Oyun dosyalarına bakılıyor, birkaç saniye sürer.", ""); }
      else if (komut == "kur") { Yaz("▶ Kurulum"); Durum("Kuruluyor …", Renk.Altin, Oyun.KUR_SURESI, ""); }
      else { Yaz("▶ " + Oyun.NEYI + " kaldırma"); Durum("Kaldırılıyor …", Renk.Altin, Oyun.DONUYOR + " Bu sırada oyunu açmayın.", ""); }
      Durumla(true);
      var t = new Thread(() => {
        string json = null, hata = null;
        try {
#if CEKIRDEK
          string program = Application.ExecutablePath, giris = "--arac " + komut + " --yuk \"" + Yuk.Klasor + "\"";
#else
          string program = Path.Combine(Yuk.Klasor, "node.exe"), giris = "\"" + Path.Combine(Yuk.Klasor, "tools", Oyun.GIRIS) + "\" " + komut;
#endif
          var bas = new ProcessStartInfo(program, giris + " --oyun \"" + oyunYolu.TrimEnd('\\') + "\" --json" + EkArg) {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8, WorkingDirectory = Path.GetTempPath(),
          };
          using (var p = Process.Start(bas)) {
            var hataMetni = new StringBuilder(); p.ErrorDataReceived += (s, e) => { if (e.Data != null) hataMetni.AppendLine(e.Data); }; p.BeginErrorReadLine();
            for (string satir; (satir = p.StandardOutput.ReadLine()) != null;) {
              if (satir.StartsWith("JSON ")) json = satir.Substring(5);
              else if (satir.StartsWith("ILERLEME ")) {
                var u = satir.Substring(9).Split(' ').Select(s => float.Parse(s, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
                BeginInvoke((Action)(() => { ilerBas = Math.Max(u[0], ilerGoster); ilerSon = Math.Max(u[1], ilerBas); ilerSn = u[2]; ilerZaman = DateTime.Now; ilerGoster = Math.Max(ilerGoster, u[0]); }));
              } else { var s2 = satir.StartsWith("ADIM ") ? satir.Substring(5) : satir; BeginInvoke((Action)(() => Yaz(s2))); }
            }
            p.WaitForExit();
            if (json == null) hata = "Kurulum aracı sonuç vermedi (çıkış " + p.ExitCode + "). " + hataMetni.ToString().Trim();
          }
        } catch (Exception e) { hata = "Kurulum aracı çalıştırılamadı: " + e.Message; }
        try { BeginInvoke((Action)(() => Bitti(komut, json, hata))); } catch (InvalidOperationException) { } // pencere kapanmış
      });
      t.IsBackground = true; t.Start();
    }

    void Bitti(string komut, string json, string hata) {
      Dictionary<string, object> r = null;
      if (json != null) try { r = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(json); } catch (Exception e) { hata = "Sonuç okunamadı: " + e.Message; }
      if (r != null && !(bool)r["tamam"]) hata = (string)r["hata"];
      if (hata != null) {
        Yaz("✗ " + hata); Durumla(false); Durum(komut == "durum" ? "Durum okunamadı" : "İşlem tamamlanamadı", Renk.Kirmizi, hata, "");
        if (ResimYolu != null) { Environment.ExitCode = 1; Resim(ResimYolu); Close(); }
        else if (komut != "durum") MessageBox.Show(this, hata, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
        return;
      }
      if (komut == "durum") { DurumGoster(r); Durumla(false); if (ResimYolu != null) { Resim(ResimYolu); Close(); } return; }
      Yaz("✓ " + r["mesaj"]); Durumla(false);
      MessageBox.Show(this, (string)r["mesaj"], Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
      Calistir("durum");
    }

    void DurumGoster(Dictionary<string, object> r) {
      sonDurum = r; string d = (string)r["durum"], ac = (string)r["aciklama"], ay = ""; object o; DateTime t;
      if (r.TryGetValue("tarih", out o) && DateTime.TryParse(o as string, null, System.Globalization.DateTimeStyles.RoundtripKind, out t)) ay = "Kuruldu: " + t.ToLocalTime().ToString("dd.MM.yyyy HH:mm");
      if (r.TryGetValue("ayrinti", out o) && o is string) ay = (string)o;
      if (OyunAcik(r)) ay = "Oyun açık. Kurmak ya da kaldırmak için önce oyunu kapatın, sonra Yenile'ye basın.";
      switch (d) {
        case "kurulu": Durum(Oyun.NE + " kurulu", Renk.Yesil, ac, ay); break;
        case "ozgun": Durum(Oyun.NE + " kurulu değil", Renk.Soluk, ac, ay); break;
        case "dil": Durum("Başka dil seçili", Renk.Sari, ac, ay); break;
        case "guncellendi": Durum("Oyun güncellendi", Renk.Sari, ac, ay); break;
        case "eksik": Durum(Oyun.NE + " eksik", Renk.Sari, ac, ay); break;
        case "yabanci": Durum("Başka bir yama kurulu", Renk.Sari, ac, ay); break;
        case "taninmadi": Durum("Oyunun sürümü tanınmadı", Renk.Sari, ac, ay); break;
        case "yol": Durum("Oyun bulunamadı", Renk.Sari, ac, ay); break;
        default: Durum("Durum anlaşılamadı", Renk.Kirmizi, ac, ay); break;
      }
    }

    [STAThread]
    static int Main(string[] args) {
      if (args.Length == 2 && args[0] == "--ac") { Yuk.Ac(args[1]); return 0; } // sınama: yalnızca içindekileri açar
#if CEKIRDEK
      if (args.Length > 1 && args[0] == "--arac") return Cekirdek.Calis(args);
#endif
      for (int i = 0; i + 1 < args.Length; i += 2) switch (args[i]) {
        case "--resim": ResimYolu = args[i + 1]; break;
        case "--ornek": Ornek = args[i + 1]; break;
        case "--oyun-klasoru": ZorlaYol = args[i + 1]; break;
        case "--ayar-kok": EkArg += " --ayar-kok \"" + args[i + 1] + "\""; break;
        case "--hesap": EkArg += " --hesap " + args[i + 1]; break;
        case "--alan": var g = args[i + 1].Split('x'); ZorlaAlan = new Size(int.Parse(g[0]), int.Parse(g[1])); break;
      }
      Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
      var p = new Pencere();
      if (ResimYolu != null) { p.StartPosition = FormStartPosition.Manual; p.Location = new Point(-10000, -10000); p.ShowInTaskbar = false; }
      try { Application.Run(p); } finally { Yuk.Sil(); }
      return Environment.ExitCode;
    }
  }
}
