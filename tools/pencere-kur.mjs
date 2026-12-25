// Pencere ile Papers, Please yaması (yama.mjs) arasındaki bağ. Pencerenin beklediği satırlar:
//   ADIM <günlüğe yazılacak söz> · ILERLEME <şimdi> <hedef> <saniye> · en sonda JSON {…}
//   node tools/pencere-kur.mjs durum|kur|geri-al --oyun <klasör> --json [--ayar-kok <klasör>] [--sahte-oyun-acik <dosya>]
// --ayar-kok yedek ve günlük klasörüdür, yoksa %LOCALAPPDATA%\PapersPleaseTR (1.0.0 sürümüyle aynı yer: onun kurduğu da
// buradan kaldırılır). --sahte-oyun-acik yalnızca sınama içindir: dosya varken oyun açık sayılır.
// Oyunun hiçbir dosyası programda yok: yamalı paket oyuncunun kendi tr.zip'inden üretilir, içerik izi YAMALI_IZ ile
// karşılaştırılır; geçici dosyaya yazılıp geri okunur, sonra tr.zip'in yerine tek adımda geçer.
// Durumlar: yol · ozgun · kurulu · taninmadi (paket ne oyunla geldiği ne de yamalı hâlinde: dokunulmaz)
// Çıkış: 0 iş oldu · 1 olmadı (nedeni JSON'da "hata").
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import crypto from 'node:crypto';
import { execFileSync } from 'node:child_process';
import { fileURLToPath } from 'node:url';
import { bicimFarklari, zipBicim, zipOku, zipYaz } from './zip.mjs';
import { ORIJINAL_SHA, icerikIzi, yamaUret } from './yama.mjs';

const YAMALI_IZ = '87792816c9465ea37262ff5de2ba3a5782de7eabf97887c869e51e5659f2b123'; // yamalı paketin içerik izi (1.0.0 ile aynı)
const BURASI = path.dirname(fileURLToPath(import.meta.url));
const args = process.argv.slice(2);
const sec = (ad) => { const i = args.indexOf(ad); return i >= 0 ? args[i + 1] : undefined; };
const komut = args[0], oyun = path.resolve(sec('--oyun') || '.');
const VERI = path.resolve(sec('--ayar-kok') ?? path.join(process.env.LOCALAPPDATA || os.homedir(), 'PapersPleaseTR'));
const YEDEK = path.join(VERI, 'tr.zip'), EXE = 'PapersPlease.exe';
const PAKET = path.join(oyun, 'PapersPlease_Data', 'StreamingAssets', 'loc', 'tr.zip');
// Oyun klasörünün kökünde: tr.zip ile aynı diskte. Adı .zip ile bitmez, oyun dil paketi sanmaz.
const GECICI = path.join(oyun, 'tr.zip.yama-gecici');
const yaz = (s) => process.stdout.write(s + '\n');
const adim = (s) => yaz('ADIM ' + s), ilerle = (a, b, sn) => yaz(`ILERLEME ${a} ${b} ${sn}`);
const bitir = (o, kod = 0) => { yaz('JSON ' + JSON.stringify(o)); process.exitCode = kod; };
const ayrinti = [`--- ${new Date().toISOString()} ${komut} ---`, `oyun: ${oyun}`];

class Sorun extends Error {} // oyuncuya olduğu gibi gösterilen
const DOGRULA = "Steam'de oyuna sağ tıklayıp Özellikler > Yüklü Dosyalar > \"Oyun dosyalarının bütünlüğünü doğrula\" deyin, sonra bu pencerede Yenile'ye basın.";
const AYRINTI = "Steam'de Özellikler > Yüklü Dosyalar'dan bütünlüğü doğrulayıp Yenile'ye basın. Düzelmezse yamanın yeni sürümü gerekir.";
const ACIKLAMA = {
  yol: "Bu klasörde Papers, Please yok. Göz At ile PapersPlease.exe'nin bulunduğu klasörü seçin.",
  ozgun: "Oyun hazır. Kur'a basın, oyunun Türkçesi onarılsın.",
  kurulu: 'Oyunu açın. Yazılar Türkçe değilse oyunun dil seçeneğinden Türkçeyi seçin.',
  taninmadi: 'Oyun güncellenmiş ya da Türkçe paketi değiştirilmiş. Bu yama paketin bu hâline kurulamaz, hiçbir şeye dokunulmadı.',
};

const sha = (b) => crypto.createHash('sha256').update(b).digest('hex');
const shaYol = (y) => { try { return sha(fs.readFileSync(y)); } catch (e) { if (e.code === 'ENOENT') return null; throw e; } };
const oku = (a) => fs.readFileSync(path.join(BURASI, a), 'utf8');
const oyunMu = (k) => fs.existsSync(path.join(k, EXE));
function oyunAcikMi() {
  const sahte = sec('--sahte-oyun-acik');
  if (sahte) return fs.existsSync(sahte);
  try { return /"PapersPlease\.exe"/i.test(execFileSync('tasklist', ['/FI', `IMAGENAME eq ${EXE}`, '/NH', '/FO', 'CSV'], { encoding: 'latin1', stdio: ['ignore', 'pipe', 'ignore'], windowsHide: true })); }
  catch { return false; } // tasklist koşmadı: oyun dosyayı tutuyorsa yerine geçirme zaten hata verir
}

function olc() {
  const s = shaYol(PAKET);
  if (s === ORIJINAL_SHA) return 'ozgun';
  if (s === null) return 'taninmadi';
  try { return icerikIzi(zipOku(PAKET)) === YAMALI_IZ ? 'kurulu' : 'taninmadi'; } catch { return 'taninmadi'; } // bozuk zip
}

function durum() {
  if (!oyunMu(oyun)) return { tamam: true, durum: 'yol', aciklama: ACIKLAMA.yol, oyunAcik: [] };
  const d = olc();
  if (d === 'taninmadi') adim(fs.existsSync(PAKET) ? 'Oyunun Türkçe paketi (tr.zip) tanınmadı.' : 'Oyunun Türkçe paketi (tr.zip) yerinde yok.');
  return { tamam: true, durum: d, aciklama: ACIKLAMA[d], oyunAcik: oyunAcikMi() ? [EXE] : [], ...(d === 'taninmadi' ? { ayrinti: AYRINTI } : {}), ...(d === 'kurulu' ? { tarih: fs.statSync(PAKET).mtime.toISOString() } : {}) };
}

let yazildi = false; // tr.zip değişti: bundan sonraki hata "dosya değişmedi" demez
/** Geçici dosyayı tr.zip'in yerine geçirir ve geri okur. */
function yerineKoy(beklenen) {
  const yeni = sha(fs.readFileSync(GECICI));
  fs.renameSync(GECICI, PAKET); yazildi = true;
  if (sha(fs.readFileSync(PAKET)) !== yeni || olc() !== beklenen) throw new Error('paket yazıldı ama geri okununca tutmadı');
}

function kur() {
  const d = olc();
  if (d === 'taninmadi') throw new Sorun(`${ACIKLAMA.taninmadi} ${DOGRULA}`);
  if (d === 'kurulu') { ilerle(100, 100, 1); return 'Yama zaten kurulu, paketi yerinde. Oyunu açabilirsiniz.'; }
  adim('Onarılmış Türkçe paket oyunun kendi paketinden hazırlanıyor …'); ilerle(5, 80, 3);
  const orijinal = fs.readFileSync(PAKET);
  const { cikti, sorun } = yamaUret(zipOku(PAKET), { duzeltmelerMetni: oku('duzeltmeler.tsv'), yerlerMetni: oku('gorsel-yerler.tsv'), log: (s) => ayrinti.push(s) });
  if (sorun || icerikIzi(cikti) !== YAMALI_IZ) throw new Sorun('Paket bu bilgisayarda beklendiği gibi hazırlanamadı, oyuna dokunulmadı.');
  adim('Özgün paket yedekleniyor, onarılmışı yazılıyor …'); ilerle(80, 95, 1);
  if (shaYol(YEDEK) !== ORIJINAL_SHA) {
    fs.mkdirSync(VERI, { recursive: true });
    fs.writeFileSync(YEDEK + '.gecici', orijinal); fs.renameSync(YEDEK + '.gecici', YEDEK);
    if (shaYol(YEDEK) !== ORIJINAL_SHA) throw new Sorun('Özgün paketin yedeği alınamadı, oyuna dokunulmadı.');
  }
  zipYaz(GECICI, cikti, zipBicim(PAKET));
  if (icerikIzi(zipOku(GECICI)) !== YAMALI_IZ || bicimFarklari(zipBicim(PAKET), zipBicim(GECICI)).length) throw new Sorun('Yazılan paket denetimden geçmedi, oyuna dokunulmadı.');
  yerineKoy('kurulu');
  adim('Paket yazıldı ve denetlendi.'); ilerle(100, 100, 1);
  return 'Yama kuruldu. Oyunu açın; yazılar Türkçe değilse oyunun dil seçeneğinden Türkçeyi seçin.';
}

function geriAl() {
  const d = olc();
  if (d === 'taninmadi') throw new Sorun(`${ACIKLAMA.taninmadi} ${DOGRULA}`);
  if (d === 'ozgun') return 'Yama zaten kurulu değil.';
  if (shaYol(YEDEK) !== ORIJINAL_SHA) throw new Sorun(`Oyunun özgün paketinin yedeği bulunamadı, hiçbir şey değiştirilmedi. ${DOGRULA}`);
  adim('Oyunun özgün Türkçe paketi geri konuyor …'); ilerle(10, 90, 1);
  fs.copyFileSync(YEDEK, GECICI);
  if (shaYol(GECICI) !== ORIJINAL_SHA) throw new Sorun('Yedek oyun klasörüne kopyalanamadı, oyuna dokunulmadı.');
  yerineKoy('ozgun');
  fs.rmSync(YEDEK, { force: true }); // oyun özgün hâlinde: yedeğe gerek kalmadı
  ilerle(100, 100, 1);
  return 'Yama kaldırıldı. Oyunun kendi Türkçesi geri kondu.';
}

const cumle = (e) => {
  const neden = e instanceof Sorun ? e.message
    : ['EPERM', 'EACCES'].includes(e.code) ? 'Oyunun klasörüne yazılamadı. Programa sağ tıklayıp "Yönetici olarak çalıştır" ile yeniden deneyin.'
      : e.code === 'EBUSY' ? 'Dosya kullanımda: oyun ya da başka bir program açık olabilir. Kapatıp yeniden deneyin.' : `Beklenmeyen bir hata: ${e.message}.`;
  return yazildi ? `${neden} İşlem yarım kaldı. ${DOGRULA}` : neden;
};
try {
  if (komut === 'durum') bitir(durum());
  else if (komut === 'kur' || komut === 'geri-al') {
    if (!oyunMu(oyun)) throw new Sorun(ACIKLAMA.yol);
    if (oyunAcikMi()) throw new Sorun('Oyun açık. Önce oyunu kapatın.');
    try { bitir({ tamam: true, mesaj: komut === 'kur' ? kur() : geriAl() }); } finally { fs.rmSync(GECICI, { force: true }); }
  } else throw new Sorun('kullanım: pencere-kur.mjs durum|kur|geri-al --oyun <klasör> --json');
} catch (e) { ayrinti.push(`HATA: ${e.stack}`); bitir({ tamam: false, hata: cumle(e) }, 1); }
if (komut !== 'durum') try { fs.mkdirSync(VERI, { recursive: true }); fs.appendFileSync(path.join(VERI, 'kurulum.log'), ayrinti.join('\n') + '\n'); } catch { /* günlük yazılamadı: işin sonucu değişmez */ }
