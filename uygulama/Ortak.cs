// Bütün oyunların Türkçe yama pencerelerinin ortak parçaları: renkler, çizim, düğme, kutu, kanal bağlantısı, klasör
// kutusu, günlük, klasör seçici. Oyuna özgü her şey (Pencere, OyunYolu) o oyunun kendi dosyasında: PoE2'de TurkceYama.cs,
// ötekilerde uygulama/oyunlar/. Buradaki bir değişiklik hepsinin görünüşünü değiştirir.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace TurkceYama {
  static class Renk {
    public static readonly Color
      Panel = Color.FromArgb(21, 16, 19), PanelAlt = Color.FromArgb(15, 11, 14), Serit = Color.FromArgb(10, 8, 9),
      Cizgi = Color.FromArgb(58, 47, 50),
      Altin = Color.FromArgb(226, 184, 104), AltinAcik = Color.FromArgb(250, 222, 160), AltinKoyu = Color.FromArgb(176, 126, 60),
      Krem = Color.FromArgb(240, 232, 218), Soluk = Color.FromArgb(184, 172, 158), Silik = Color.FromArgb(128, 116, 106),
      Yesil = Color.FromArgb(118, 214, 146), Sari = Color.FromArgb(240, 182, 92), Kirmizi = Color.FromArgb(236, 108, 92),
      Vurgu = Color.FromArgb(168, 106, 38), VurguAcik = Color.FromArgb(188, 122, 46), VurguKoyu = Color.FromArgb(146, 90, 32);
  }

  // Küçük ekranda pencere orantılı küçülür: yerleşim mantıksal birimde (860×672), çizim ScaleTransform ile,
  // parça konumları Fiz ile ekran pikseline çevrilir
  static class Olcek {
    public static float S = 1f;
    public static int F(float v) { return (int)Math.Round(v * S); }
    public static Rectangle Fiz(Rectangle r) { int x = F(r.X), y = F(r.Y); return new Rectangle(x, y, F(r.Right) - x, F(r.Bottom) - y); }
  }

  // Gömülü yazı tipleri ve resimler (derle.mjs /resource ile koyar)
  static class Sanat {
    static readonly PrivateFontCollection fontlar = new PrivateFontCollection();
    static readonly Dictionary<string, FontFamily> aileler = new Dictionary<string, FontFamily>();
    static readonly List<IntPtr> bellek = new List<IntPtr>();

    public static Stream Akis(string ad) { return Assembly.GetExecutingAssembly().GetManifestResourceStream(ad); }
    public static Image Resim(string ad) { var s = Akis(ad); return s == null ? null : Image.FromStream(s); }

    // gömülü yazı tipi (yalnızca başlık); yoksa Windows'un yakın yazı tipine düşer
    public static Font Yazi(string ad, float boy, FontStyle stil, string yedek) {
      FontFamily aile;
      if (!aileler.TryGetValue(ad, out aile)) {
        aile = null;
        var s = Akis(ad);
        if (s != null) {
          var b = new byte[s.Length]; s.Read(b, 0, b.Length);
          var p = Marshal.AllocCoTaskMem(b.Length); Marshal.Copy(b, 0, p, b.Length); bellek.Add(p);
          var onceki = fontlar.Families.Select(f => f.Name).ToList();
          fontlar.AddMemoryFont(p, b.Length);
          aile = fontlar.Families.FirstOrDefault(f => !onceki.Contains(f.Name));
        }
        aileler[ad] = aile;
      }
      if (aile != null) foreach (var st in new[] { stil, FontStyle.Regular, FontStyle.Bold })
        if (aile.IsStyleAvailable(st)) return new Font(aile, boy, st, GraphicsUnit.Pixel);
      return new Font(yedek, boy, stil, GraphicsUnit.Pixel);
    }
    // gövde metni: Windows'un kendi yazı tipi (Türkçe harfleri tam, küçük boyda okunaklı)
    public static Font Govde(float boy) { return new Font("Segoe UI", boy, FontStyle.Regular, GraphicsUnit.Pixel); }
    public static Font Kalin(float boy) { return new Font("Segoe UI Semibold", boy, FontStyle.Regular, GraphicsUnit.Pixel); }
  }

  static class Cizim {
    public static GraphicsPath Yuvarlak(RectangleF r, float y) {
      var p = new GraphicsPath(); float d = y * 2;
      p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
      p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
      p.CloseFigure(); return p;
    }
    public static void Hazirla(Graphics g) {
      // resim ölçeklemede bilinear: bicubic'in eksi lobu saydam kenarda alfayı renkten küçük bırakıyor (geçersiz
      // önçarpımlı piksel), zemine binince tek tük tam beyaz nokta oluyordu (logo kenarı)
      g.SmoothingMode = SmoothingMode.AntiAlias; g.InterpolationMode = InterpolationMode.HighQualityBilinear;
      g.PixelOffsetMode = PixelOffsetMode.HighQuality; g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
    }
    public static SizeF Olc(Graphics g, string s, Font f) { return g.MeasureString(s, f, PointF.Empty, StringFormat.GenericTypographic); }
    public static void Yaz(Graphics g, string s, Font f, Color c, float x, float y) {
      using (var b = new SolidBrush(c)) g.DrawString(s, f, b, x, y, StringFormat.GenericTypographic);
    }
    public static void Yaz(Graphics g, string s, Font f, Color c, RectangleF r) {
      using (var b = new SolidBrush(c)) g.DrawString(s, f, b, r, StringFormat.GenericTypographic);
    }
    // harf aralıklı yazı (başlık, bölüm etiketi); döner: genişlik
    public static float Aralikli(Graphics g, string s, Font f, Brush b, float x, float y, float aralik, bool yalnizOlc) {
      float x0 = x;
      foreach (char c in s) {
        var w = Olc(g, c.ToString(), f).Width; if (c == ' ') w = f.Size * 0.32f;
        if (!yalnizOlc) g.DrawString(c.ToString(), f, b, x, y, StringFormat.GenericTypographic);
        x += w + aralik;
      }
      return x - x0 - aralik;
    }
  }

  // Zemini pencerenin önceden çizilmiş arka resminden alan, kendi üstünü çizen parça
  class Parca : Control {
    public Parca() {
      SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
        ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
      SetStyle(ControlStyles.Selectable, false);
    }
    // mantıksal boyut (çizim ScaleTransform altında)
    protected float W { get { return Width / Olcek.S; } }
    protected float H { get { return Height / Olcek.S; } }
    protected override void OnPaintBackground(PaintEventArgs e) {
      var p = Parent as Pencere;
      if (p != null && p.Arka != null) e.Graphics.DrawImage(p.Arka, new Rectangle(0, 0, Width, Height), Bounds, GraphicsUnit.Pixel);
    }
  }

  // Düğme: kurulum programlarındaki gibi düz, köşeleri az yuvarlak. Tür: birincil (dolu), olağan, bağlantı (yalnızca yazı)
  class Dugme : Parca {
    public enum Tur { Olagan, Birincil, Bag }
    public Tur Cesit; public bool Pasif; bool uzerinde, basili;
    public Dugme(string yazi, Tur tur) { Text = yazi; Cesit = tur; Cursor = Cursors.Hand; }
    public void Ayarla(bool pasif) { Pasif = pasif; Cursor = pasif ? Cursors.Default : Cursors.Hand; Invalidate(); }
    protected override void OnMouseEnter(EventArgs e) { uzerinde = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { uzerinde = basili = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { basili = true; Invalidate(); base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { basili = false; Invalidate(); base.OnMouseUp(e); }
    protected override void OnClick(EventArgs e) { if (!Pasif) base.OnClick(e); }
    protected override void OnPaint(PaintEventArgs e) {
      var g = e.Graphics; Cizim.Hazirla(g); g.ScaleTransform(Olcek.S, Olcek.S);
      bool canli = !Pasif && uzerinde, bas = canli && basili;
      if (Cesit == Tur.Bag) {
        using (var f = Sanat.Govde(12.5f)) {
          var o = Cizim.Olc(g, Text, f); float x = W - o.Width - 1, y = (H - o.Height) / 2f;
          Color c = Pasif ? Renk.Silik : canli ? Renk.AltinAcik : Renk.Altin;
          Cizim.Yaz(g, Text, f, c, x, y);
          if (canli) using (var k = new Pen(c, 1f)) g.DrawLine(k, x, y + o.Height + 1, x + o.Width, y + o.Height + 1);
        }
        return;
      }
      Color dolgu, kenar, yazi;
      if (Pasif) { dolgu = Color.FromArgb(30, 25, 28); kenar = Color.FromArgb(62, 54, 54); yazi = Color.FromArgb(112, 102, 96); }
      else if (Cesit == Tur.Birincil) { dolgu = bas ? Renk.VurguKoyu : canli ? Renk.VurguAcik : Renk.Vurgu; kenar = Color.FromArgb(214, 158, 80); yazi = Color.FromArgb(255, 249, 238); }
      else { dolgu = bas ? Color.FromArgb(32, 25, 28) : canli ? Color.FromArgb(56, 45, 49) : Color.FromArgb(40, 32, 36); kenar = canli ? Color.FromArgb(160, 128, 92) : Color.FromArgb(98, 82, 78); yazi = Renk.Krem; }
      var r = new RectangleF(0.5f, 0.5f, W - 1, H - 1);
      using (var yol = Cizim.Yuvarlak(r, 3)) {
        using (var b = new SolidBrush(dolgu)) g.FillPath(b, yol);
        using (var k = new Pen(kenar, 1f)) g.DrawPath(k, yol);
      }
      using (var f = Sanat.Kalin(15f)) {
        var o = Cizim.Olc(g, Text, f);
        Cizim.Yaz(g, Text, f, yazi, (W - o.Width) / 2f, (H - o.Height) / 2f);
      }
    }
  }

  // Kanal bağlantısı: çizim simgesi + ad; tıklanınca sayfa kullanıcının tarayıcısında açılır (pencere internete bağlanmaz)
  class Kanal : Parca {
    const float SIMGE = 24, ARA = 7;
    public readonly string Adres; readonly Image simge; bool uzerinde;
    public Kanal(string ad, string dosya, string adres) { Text = ad; Adres = adres; simge = Sanat.Resim(dosya); Cursor = Cursors.Hand; }
    // mantıksal genişlik: simge + ara + yazı
    public int Genislik() {
      using (var b = new Bitmap(1, 1)) using (var g = Graphics.FromImage(b)) using (var f = Sanat.Govde(13f))
        return (int)Math.Ceiling(SIMGE + ARA + Cizim.Olc(g, Text, f).Width) + 3;
    }
    protected override void OnMouseEnter(EventArgs e) { uzerinde = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { uzerinde = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnClick(EventArgs e) {
      base.OnClick(e);
      try { using (Process.Start(new ProcessStartInfo(Adres) { UseShellExecute = true })) { } }
      catch (Exception) { MessageBox.Show(FindForm(), "Tarayıcı açılamadı. Adres: " + Adres, FindForm().Text, MessageBoxButtons.OK, MessageBoxIcon.Information); }
    }
    protected override void OnPaint(PaintEventArgs e) {
      var g = e.Graphics; Cizim.Hazirla(g); g.ScaleTransform(Olcek.S, Olcek.S);
      if (simge != null) g.DrawImage(simge, 0, (H - SIMGE) / 2f, SIMGE, SIMGE);
      using (var f = Sanat.Govde(13f)) {
        var o = Cizim.Olc(g, Text, f); float x = SIMGE + ARA, y = (H - o.Height) / 2f; Color c = uzerinde ? Renk.AltinAcik : Renk.Soluk;
        Cizim.Yaz(g, Text, f, c, x, y);
        if (uzerinde) using (var k = new Pen(c, 1f)) g.DrawLine(k, x, y + o.Height + 1, x + o.Width, y + o.Height + 1);
      }
    }
  }

  class Kutu : Parca {
    public bool Isaretli, Pasif; bool uzerinde;
    public Kutu(string yazi) { Text = yazi; Cursor = Cursors.Hand; }
    public void Ayarla(bool pasif) { Pasif = pasif; Cursor = pasif ? Cursors.Default : Cursors.Hand; Invalidate(); }
    protected override void OnMouseEnter(EventArgs e) { uzerinde = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { uzerinde = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnClick(EventArgs e) { if (Pasif) return; Isaretli = !Isaretli; Invalidate(); base.OnClick(e); }
    protected override void OnPaint(PaintEventArgs e) {
      var g = e.Graphics; Cizim.Hazirla(g); g.ScaleTransform(Olcek.S, Olcek.S);
      float k = 18, y = (H - k) / 2f;
      var kare = new RectangleF(0.5f, y, k, k);
      bool dolu = Isaretli && !Pasif;
      using (var yol = Cizim.Yuvarlak(kare, 2)) {
        using (var f = new SolidBrush(dolu ? Renk.Vurgu : Color.FromArgb(14, 11, 13))) g.FillPath(f, yol);
        using (var c = new Pen(Pasif ? Renk.Silik : dolu ? Color.FromArgb(214, 158, 80) : uzerinde ? Renk.Altin : Color.FromArgb(150, 132, 114), 1f)) g.DrawPath(c, yol);
      }
      if (Isaretli) using (var t = new Pen(Pasif ? Renk.Soluk : Color.White, 2f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
        g.DrawLines(t, new[] { new PointF(4.5f, y + 9.5f), new PointF(8f, y + 13f), new PointF(14f, y + 5f) });
      using (var f = Sanat.Govde(16.5f)) {
        var o = Cizim.Olc(g, Text, f);
        Cizim.Yaz(g, Text, f, Pasif ? Renk.Soluk : Renk.Krem, k + 10, (H - o.Height) / 2f);
      }
    }
  }

  // Oyun klasörü kutusu: yolu gösterir (uzunsa ortadan kısaltılır); tıklanınca Göz At ile aynı iş
  class YolKutusu : Parca {
    public string Yol = "", Bos = "Oyun bulunamadı. Göz At ile oyunun klasörünü seçin."; public bool Pasif; bool uzerinde;
    public YolKutusu() { Cursor = Cursors.Hand; }
    public void Ayarla(bool pasif) { Pasif = pasif; Cursor = pasif ? Cursors.Default : Cursors.Hand; Invalidate(); }
    protected override void OnMouseEnter(EventArgs e) { uzerinde = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { uzerinde = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnClick(EventArgs e) { if (!Pasif) base.OnClick(e); }
    protected override void OnPaint(PaintEventArgs e) {
      var g = e.Graphics; Cizim.Hazirla(g); g.ScaleTransform(Olcek.S, Olcek.S);
      var r = new RectangleF(0.5f, 0.5f, W - 1, H - 1);
      using (var yol = Cizim.Yuvarlak(r, 3)) {
        using (var f = new SolidBrush(Color.FromArgb(12, 9, 11))) g.FillPath(f, yol);
        using (var c = new Pen(uzerinde && !Pasif ? Color.FromArgb(160, 128, 92) : Renk.Cizgi)) g.DrawPath(c, yol);
      }
      bool bos = Yol == "";
      using (var f = Sanat.Govde(13.5f)) using (var b = new SolidBrush(bos ? Renk.Sari : Pasif ? Renk.Soluk : Renk.Krem))
      using (var sf = new StringFormat(StringFormat.GenericTypographic) { Trimming = StringTrimming.EllipsisPath, FormatFlags = StringFormatFlags.NoWrap, LineAlignment = StringAlignment.Center }) {
        g.DrawString(bos ? Bos : Yol, f, b, new RectangleF(11, 0, W - 20, H), sf);
      }
    }
  }

  // Günlük: son satırlar; tekerlekle kaydırılır, sağ tık → kopyala
  class Gunluk : Parca {
    readonly List<string> satirlar = new List<string>(); int kaydir;
    public Gunluk() {
      var m = new ContextMenuStrip();
      m.Items.Add("Günlüğü kopyala", null, delegate { if (satirlar.Count > 0) Clipboard.SetText(string.Join(Environment.NewLine, satirlar)); });
      ContextMenuStrip = m;
    }
    public void Ekle(string s) { satirlar.Add(s); kaydir = 0; Invalidate(); }
    public string Hepsi { get { return string.Join(Environment.NewLine, satirlar); } }
    protected override void OnMouseWheel(MouseEventArgs e) {
      kaydir = Math.Max(0, Math.Min(Math.Max(0, satirlar.Count - 1), kaydir + (e.Delta > 0 ? 1 : -1))); Invalidate();
    }
    protected override void OnMouseEnter(EventArgs e) { Focus(); base.OnMouseEnter(e); }
    protected override void OnPaint(PaintEventArgs e) {
      var g = e.Graphics; Cizim.Hazirla(g); g.ScaleTransform(Olcek.S, Olcek.S);
      var r = new RectangleF(0.5f, 0.5f, W - 1, H - 1);
      using (var yol = Cizim.Yuvarlak(r, 2)) {
        using (var f = new SolidBrush(Color.FromArgb(12, 9, 11))) g.FillPath(f, yol);
        using (var c = new Pen(Renk.Cizgi)) g.DrawPath(c, yol);
      }
      using (var f = Sanat.Govde(12.5f)) {
        float sat = 18, y = Math.Min(H - 8 - sat, 8 + sat * (satirlar.Count - 1 - kaydir)); // az satır üstten başlar
        int son = satirlar.Count - 1 - kaydir;
        g.SetClip(new RectangleF(10, 4, W - 20, H - 8));
        for (int i = son; i >= 0 && y > -sat; i--, y -= sat) {
          var s = satirlar[i]; int ara = s.IndexOf("  ");
          if (ara == 8) { Cizim.Yaz(g, s.Substring(0, 8), f, Renk.Silik, 12, y); Cizim.Yaz(g, s.Substring(10), f, i == satirlar.Count - 1 ? Renk.Soluk : Renk.Silik, 74, y); }
          else Cizim.Yaz(g, s, f, Renk.Soluk, 12, y);
        }
        g.ResetClip();
        if (kaydir > 0) Cizim.Yaz(g, "▼", f, Renk.Altin, W - 22, H - 22);
      }
    }
  }

  // Klasör seçici: Dosya Gezgini görünümlü olağan pencere (IFileOpenDialog, FOS_PICKFOLDERS). .NET Framework'ün
  // FolderBrowserDialog'u yalnızca klasör ağacı gösteriyor, adres çubuğu ve arama yok; o yalnızca bu açılamazsa kullanılır.
  static class KlasorSec {
    [ComImport, Guid("DC1C5A9C-E88A-4DDE-A5A1-60F82A20AEF7")] class DosyaAc { }
    [ComImport, Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellItem {
      void BindToHandler(IntPtr a, IntPtr b, IntPtr c, out IntPtr d);
      void GetParent(out IShellItem a);
      void GetDisplayName(uint tur, [MarshalAs(UnmanagedType.LPWStr)] out string ad);
    }
    // sıra Windows'un tanımındaki sıra: kullanılmayanlar da yerinde durmalı
    [ComImport, Guid("42F85136-DB7E-439C-85F1-E4075D135FC8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IFileDialog {
      [PreserveSig] int Show(IntPtr sahip);
      void SetFileTypes(uint n, IntPtr a); void SetFileTypeIndex(uint i); void GetFileTypeIndex(out uint i);
      void Advise(IntPtr a, out uint b); void Unadvise(uint a);
      void SetOptions(uint o); void GetOptions(out uint o);
      void SetDefaultFolder(IShellItem a); void SetFolder(IShellItem a); void GetFolder(out IShellItem a);
      void GetCurrentSelection(out IShellItem a);
      void SetFileName([MarshalAs(UnmanagedType.LPWStr)] string a); void GetFileName([MarshalAs(UnmanagedType.LPWStr)] out string a);
      void SetTitle([MarshalAs(UnmanagedType.LPWStr)] string a);
      void SetOkButtonLabel([MarshalAs(UnmanagedType.LPWStr)] string a);
      void SetFileNameLabel([MarshalAs(UnmanagedType.LPWStr)] string a);
      void GetResult(out IShellItem a);
    }
    [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
    static extern void SHCreateItemFromParsingName(string yol, IntPtr bc, [In] ref Guid iid, out IShellItem oge);
    const uint KLASOR = 0x20, DOSYA_SISTEMI = 0x40, YOL_VAR = 0x800, DOSYA_YOLU = 0x80058000;
    const int VAZGECILDI = unchecked((int)0x800704C7);

    public static string Sor(IntPtr sahip, string baslik, string bas) {
      try {
        var d = (IFileDialog)new DosyaAc();
        try {
          uint o; d.GetOptions(out o); d.SetOptions(o | KLASOR | DOSYA_SISTEMI | YOL_VAR);
          d.SetTitle(baslik); d.SetOkButtonLabel("Bu klasörü seç");
          if (!string.IsNullOrEmpty(bas) && Directory.Exists(bas)) {
            var iid = typeof(IShellItem).GUID; IShellItem b; SHCreateItemFromParsingName(bas, IntPtr.Zero, ref iid, out b); d.SetFolder(b);
          }
          int s = d.Show(sahip);
          if (s == VAZGECILDI) return null;
          if (s != 0) Marshal.ThrowExceptionForHR(s);
          IShellItem r; string yol; d.GetResult(out r); r.GetDisplayName(DOSYA_YOLU, out yol);
          return yol;
        } finally { Marshal.FinalReleaseComObject(d); }
      } catch (Exception) {
        using (var e = new FolderBrowserDialog { Description = baslik, ShowNewFolderButton = false }) {
          if (!string.IsNullOrEmpty(bas)) e.SelectedPath = bas;
          return e.ShowDialog() == DialogResult.OK ? e.SelectedPath : null;
        }
      }
    }
  }
}
