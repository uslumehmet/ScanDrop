'use strict';

// Karekoddaki gizli kod adres çubuğunda ve geçmişte kalmasın.
history.replaceState(null, '', '/');

const bul = id => document.getElementById(id);
// iPad kendini Mac olarak tanıtabiliyor.
const iphone = /iPhone|iPad|Macintosh/.test(navigator.userAgent) && navigator.maxTouchPoints > 0;

function boyutYaz(bayt) {
  const birimler = ['B', 'KB', 'MB', 'GB', 'TB'];
  let i = 0;
  while (bayt >= 1024 && i < birimler.length - 1) { bayt /= 1024; i++; }
  return bayt.toLocaleString(T('tr-TR', 'en-US'), { maximumFractionDigits: i === 0 || bayt >= 100 ? 0 : 1 }) + ' ' + birimler[i];
}

function oge(etiket, sinif, yazi) {
  const e = document.createElement(etiket);
  if (sinif) e.className = sinif;
  if (yazi !== undefined) e.textContent = yazi;
  return e;
}

function dugme(yazi, tiklaninca) {
  const d = oge('button', '', yazi);
  d.type = 'button';
  d.addEventListener('click', tiklaninca);
  return d;
}

/* ---- Bilgisayara gönderme: dosyalar sırayla gider ---- */

const sira = [];
let suren = null;

function sirayaEkle(girdi) {
  for (const dosya of girdi.files) {
    const satir = oge('li', 'satir');
    const cubuk = oge('progress');
    cubuk.max = 1;
    cubuk.value = 0;
    const is = { dosya, satir, cubuk, bilgi: oge('p', 'bilgi', T('Sırada', 'Waiting')), islemler: oge('div', 'islemler') };
    satir.append(oge('p', 'ad', dosya.name), cubuk, is.bilgi, is.islemler);
    is.islemler.append(dugme(T('Vazgeç', 'Cancel'), () => vazgec(is)));
    bul('gidenler').prepend(satir);
    sira.push(is);
  }
  girdi.value = '';
  siradakiniGonder();
}

function vazgec(is) {
  const yer = sira.indexOf(is);
  if (yer >= 0) sira.splice(yer, 1);
  if (is.istek) is.istek.abort();
  is.satir.remove();
}

const HATALAR = {
  'boyut-yok': T('Dosyanın boyutu bilinmiyor.', 'The file size is unknown.'),
  'yer-yok': T('Bilgisayarda yeterli yer yok.', 'Not enough space on the computer.'),
  'kaydedilemedi': T('Bilgisayar dosyayı kaydedemedi.', 'The computer could not save the file.'),
};

function siradakiniGonder() {
  if (suren || sira.length === 0) return;
  const is = suren = sira.shift();
  const istek = is.istek = new XMLHttpRequest();
  istek.open('POST', '/api/yukle?ad=' + encodeURIComponent(is.dosya.name));
  istek.setRequestHeader('X-Aktar', '1');
  istek.setRequestHeader('Content-Type', 'application/octet-stream');
  istek.upload.onprogress = o => {
    is.cubuk.value = is.dosya.size ? o.loaded / is.dosya.size : 1;
    is.bilgi.textContent = boyutYaz(o.loaded) + ' / ' + boyutYaz(is.dosya.size);
  };
  istek.onload = () => {
    if (istek.status === 200) return bitti(is);
    let neden = T('Gönderilemedi.', 'Could not be sent.');
    if (istek.status === 403) neden = T('Bağlantı kapandı. Karekodu yeniden okut.', 'The connection is closed. Scan the QR code again.');
    else try { neden = HATALAR[JSON.parse(istek.responseText).hata] || neden; } catch { /* düz hata */ }
    olmadi(is, neden);
  };
  istek.onerror = () => olmadi(is, T('Yarıda kaldı. İki cihaz da aynı ağda mı, bak.', 'Interrupted. Check that both devices are on the same network.'));
  istek.onloadend = () => {
    is.istek = null;
    suren = null;
    siradakiniGonder();
  };
  istek.send(is.dosya);
}

function bitti(is) {
  is.cubuk.remove();
  is.islemler.replaceChildren();
  is.bilgi.textContent = T('Bilgisayara gönderildi, ', 'Sent to the computer, ') + boyutYaz(is.dosya.size);
}

function olmadi(is, neden) {
  is.satir.classList.add('hata');
  is.bilgi.textContent = neden;
  is.islemler.replaceChildren(
    dugme(T('Yeniden dene', 'Try again'), () => {
      is.satir.classList.remove('hata');
      is.cubuk.value = 0;
      is.bilgi.textContent = T('Sırada', 'Waiting');
      is.islemler.replaceChildren(dugme(T('Vazgeç', 'Cancel'), () => vazgec(is)));
      sira.push(is);
      siradakiniGonder();
    }),
    dugme(T('Listeden kaldır', 'Remove from list'), () => is.satir.remove()));
}

bul('foto').addEventListener('change', o => sirayaEkle(o.target));
bul('dosya').addEventListener('change', o => sirayaEkle(o.target));
addEventListener('beforeunload', o => { if (suren) o.preventDefault(); });

bul('metinFormu').addEventListener('submit', async o => {
  o.preventDefault();
  const metin = bul('metin').value.trim();
  const sonuc = bul('metinSonuc');
  if (!metin) { sonuc.textContent = T('Önce bir şey yaz.', 'Type something first.'); return; }
  try {
    const cevap = await fetch('/api/metin', { method: 'POST', headers: { 'X-Aktar': '1', 'Content-Type': 'text/plain; charset=utf-8' }, body: metin });
    if (!cevap.ok) throw 0;
    bul('metin').value = '';
    sonuc.textContent = T('Metin gönderildi.', 'Text sent.');
  } catch {
    sonuc.textContent = T('Metin gönderilemedi, yazdığın duruyor. Yeniden dene.', 'Could not send. Your text is still here, try again.');
  }
});

/* ---- Bilgisayardan gelenler ---- */

function kopyala(metin, d) {
  // Yerel adreste yeni kopyalama yöntemi kapalı olduğu için eski yöntem kullanılıyor.
  const alan = oge('textarea');
  alan.value = metin;
  alan.readOnly = true;
  document.body.append(alan);
  alan.select();
  alan.setSelectionRange(0, metin.length);
  const oldu = document.execCommand('copy');
  alan.remove();
  d.textContent = oldu ? T('Kopyalandı', 'Copied') : T('Kopyalanamadı, basılı tutup seç', 'Could not copy, press and hold to select');
  setTimeout(() => { d.textContent = T('Kopyala', 'Copy'); }, 2000);
}

/** Safari'de resme basılı tutunca çıkan menüden Fotoğraflar'a kaydedilir. */
function resimleriAc(resimler) {
  bul('resimAnlatim').textContent = resimler.length > 1
    ? T('Her resme basılı tut, “Fotoğraflar’a Kaydet”e dokun.', 'Press and hold each picture, then tap “Save to Photos”.')
    : T('Resme basılı tut, sonra “Fotoğraflar’a Kaydet”e dokun.', 'Press and hold the picture, then tap “Save to Photos”.');
  bul('resimler').replaceChildren(...resimler.map(g => {
    const resim = oge('img');
    if (resimler.length > 1) resim.loading = 'lazy';
    resim.alt = g.ad;
    resim.src = '/dosya/' + g.id + '?goster=1';
    return resim;
  }));
  bul('resimPenceresi').showModal();
}
bul('resimKapat').addEventListener('click', () => bul('resimPenceresi').close());
bul('resimPenceresi').addEventListener('close', () => bul('resimler').replaceChildren());

function gelenSatiri(gelen) {
  const satir = oge('li', 'satir');
  const islemler = oge('div', 'islemler');
  if (gelen.metin !== null) {
    satir.append(oge('p', 'metin', gelen.metin));
    const d = dugme(T('Kopyala', 'Copy'), () => kopyala(gelen.metin, d));
    islemler.append(d);
    if (/^https?:\/\/\S+$/i.test(gelen.metin)) {
      const bag = oge('a', '', T('Bağlantıyı aç', 'Open link'));
      bag.href = gelen.metin;
      bag.target = '_blank';
      bag.rel = 'noopener noreferrer';
      islemler.append(bag);
    }
  } else {
    const bilgi = oge('p', 'bilgi', boyutYaz(gelen.boyut));
    satir.append(oge('p', 'ad', gelen.ad), bilgi);
    if (iphone && gelen.galeri && (yardimci || gelen.resim))
      islemler.append(dugme(T('Galeriye kaydet', 'Save to gallery'), () => yardimci ? birlikteKaydet([gelen]) : resimleriAc([gelen])));
    // Safari'nin düz indirmesi yer sormaz; menüyü yardımcı sayfa açar. Belleğe sığmayacak dosyada yalnızca İndir kalır.
    if (iphone && !gelen.galeri && yardimci && gelen.boyut <= BELLEK_SINIRI)
      islemler.append(dugme(T('Dosyalar’a kaydet', 'Save to Files'), () => birlikteKaydet([gelen])));
    const indir = indirmeBagi(gelen);
    indir.addEventListener('click', () => {
      alinan.add(gelen.id);
      topluCiz();
      if (iphone) bilgi.textContent = boyutYaz(gelen.boyut) + T('. İnince Dosyalar uygulamasında, İndirilenler’de durur.', '. Once downloaded, it is in the Files app under Downloads.');
    });
    islemler.append(indir);
  }
  satir.append(islemler);
  return satir;
}

function indirmeBagi(gelen) {
  const bag = oge('a', '', T('İndir', 'Download'));
  bag.href = '/dosya/' + gelen.id;
  bag.download = gelen.ad;
  return bag;
}

const cizilen = new Map();
function gelenleriCiz(gelenler) {
  const idler = new Set(gelenler.map(g => g.id));
  for (const [id, satir] of cizilen) if (!idler.has(id)) { satir.remove(); cizilen.delete(id); }
  for (const gelen of [...gelenler].reverse()) {
    if (cizilen.has(gelen.id)) continue;
    const satir = gelenSatiri(gelen);
    cizilen.set(gelen.id, satir);
    bul('gelenler').prepend(satir);
  }
  bul('bos').hidden = gelenler.length > 0;
  bul('temizle').hidden = gelenler.length === 0;
  sonGelenler = gelenler;
  topluCiz();
}

/** Yalnızca listeyi boşaltır; dosyaların bilgisayardaki ve telefondaki kopyaları durur. */
bul('temizle').addEventListener('click', async () => {
  const son = Math.max(...sonGelenler.map(g => g.id));
  try {
    const cevap = await fetch('/api/temizle?son=' + son, { method: 'POST', headers: { 'X-Aktar': '1' } });
    if (!cevap.ok) throw 0;
    bul('topluDurum').textContent = '';
    gelenleriCiz(sonGelenler.filter(g => g.id > son));
  } catch {
    bul('topluDurum').textContent = T('Liste temizlenemedi. Yeniden dene.', 'Could not clear the list. Try again.');
  }
});

/* ---- Hepsini birden alma ---- */

let yardimci = null; // iPhone'da hepsini galeriye kaydeden güvenli sayfanın adresi, yoksa null
let sonGelenler = [];
let topluCizilen = '';
let mesgul = false;
let kayit = null; // yardımcı sayfada süren kaydetme
const alinan = new Set();

function topluCiz() {
  if (mesgul) return;
  const bekleyen = sonGelenler.filter(g => g.metin === null && !alinan.has(g.id));
  const secenekler = [];
  if (!iphone) {
    if (bekleyen.length > 1) secenekler.push([T('Hepsini indir', 'Download all'), bekleyen, hepsiniIndir]);
  } else {
    // Yardımcı sayfa yoksa resimler basılı tutularak kaydedilir; video ve belge için bu yol yok.
    const galeri = bekleyen.filter(g => yardimci ? g.galeri : g.resim);
    const belge = yardimci ? bekleyen.filter(g => !g.galeri) : [];
    if (galeri.length > 1) secenekler.push([
      galeri.every(g => g.resim) ? T('Fotoğrafları galeriye kaydet', 'Save photos to gallery') : T('Fotoğraf ve videoları galeriye kaydet', 'Save photos and videos to gallery'),
      galeri, yardimci ? birlikteKaydet : resimleriAc]);
    if (belge.length > 1) secenekler.push([T('Dosyaları kaydet', 'Save files'), belge, birlikteKaydet]);
  }

  const ozet = JSON.stringify(secenekler.map(([yazi, liste]) => [yazi, liste.map(g => g.id)]));
  if (ozet === topluCizilen) return; // Parmağın altındaki düğme boşuna yenilenmesin
  topluCizilen = ozet;
  bul('toplu').replaceChildren(...secenekler.map(([yazi, liste, yap]) => {
    const d = dugme(`${yazi} (${liste.length})`, () => yap(liste));
    d.className = 'dugme';
    return d;
  }));
}

function mesgulYap(durum, yazi = '') {
  mesgul = durum;
  for (const d of [bul('temizle'), ...bul('toplu').children]) d.disabled = durum;
  bul('topluDurum').textContent = yazi;
  if (!durum) topluCiz();
}

async function hepsiniIndir(liste) {
  for (const [sira, gelen] of liste.entries()) {
    mesgulYap(true, T(`${sira + 1} / ${liste.length} indiriliyor. Tarayıcı izin isterse “İzin ver”e dokun.`, `Downloading ${sira + 1} of ${liste.length}. If the browser asks, tap “Allow”.`));
    indirmeBagi(gelen).click();
    alinan.add(gelen.id);
    await new Promise(r => setTimeout(r, 600)); // Peş peşe başlayan indirmeleri tarayıcı düşürebiliyor
  }
  mesgulYap(false);
}

/** iPhone paylaşılan dosyaların hepsini belleğe alır; çok dosya varsa gruplar hâlinde kaydedilir. */
const BELLEK_SINIRI = 300 * 1024 * 1024;
function ilkGrup(liste) {
  const grup = [];
  let boyut = 0;
  for (const gelen of liste) {
    boyut += gelen.boyut;
    if (grup.length === 30 || (grup.length && boyut > BELLEK_SINIRI)) break;
    grup.push(gelen);
  }
  return grup;
}

/** Dosyaları önce telefona alır, sonra yardımcı sayfaya geçirir. Oradan paylaşım menüsü açılır. */
async function birlikteKaydet(liste) {
  if (mesgul) return;
  const grup = ilkGrup(liste);
  const dosyalar = [];
  try {
    for (const gelen of grup) {
      mesgulYap(true, T(`${dosyalar.length + 1} / ${grup.length} hazırlanıyor…`, `Preparing ${dosyalar.length + 1} of ${grup.length}…`));
      const cevap = await fetch('/dosya/' + gelen.id);
      if (!cevap.ok) throw 0;
      dosyalar.push(new File([await cevap.blob()], gelen.ad, { type: gelen.tur }));
    }
  } catch {
    mesgulYap(false, T('Dosyalar alınamadı. Yeniden dene.', 'Could not get the files. Try again.'));
    return;
  }
  kayit = { grup, dosyalar, pencere: null };
  // Hazırlık uzun sürdüyse Safari yeni sayfayı ancak yeni bir dokunuşla açar.
  if (navigator.userActivation?.isActive !== false && yardimciyiAc()) return;
  mesgulYap(false, T('Dosyalar hazır.', 'The files are ready.'));
  const devam = dugme(T('Devam et', 'Continue'), yardimciyiAc);
  devam.className = 'dugme ana';
  bul('toplu').replaceChildren(devam);
  topluCizilen = 'devam';
  mesgul = true;
}

function yardimciyiAc() {
  const bu = kayit;
  bu.pencere = window.open(yardimci, '_blank');
  if (!bu.pencere) return false;
  mesgulYap(true, T('Açılan sayfadan devam et.', 'Continue on the page that opened.'));
  setTimeout(() => {
    if (kayit !== bu || bu.duydu) return;
    kayit = null;
    topluCizilen = '';
    mesgulYap(false, T('Yardımcı sayfa açılmadı, internet bağlantısı gerekiyor.', 'The helper page did not open, it needs an internet connection.'));
    const resimler = bu.grup.filter(g => g.resim);
    if (resimler.length === 0) return;
    const tekTek = dugme(T('Tek tek kaydet', 'Save one by one'), () => resimleriAc(resimler));
    tekTek.className = 'dugme';
    bul('toplu').append(tekTek);
  }, 10000);
  return true;
}

addEventListener('message', o => {
  if (!kayit || o.source !== kayit.pencere || o.origin !== new URL(yardimci).origin) return;
  if (o.data === 'hazir') {
    kayit.duydu = true;
    o.source.postMessage({ galeri: kayit.grup.every(g => g.galeri), dosyalar: kayit.dosyalar }, o.origin);
  } else if (o.data === 'bitti' || o.data === 'vazgecti') {
    if (o.data === 'bitti') for (const gelen of kayit.grup) alinan.add(gelen.id);
    kayit = null;
    topluCizilen = '';
    mesgulYap(false);
  }
});

/* ---- Bağlantı durumu ---- */

let kacirilan = 0;
function durumYaz(baslik, durum, kopuk) {
  if (bul('baslik').textContent !== baslik) bul('baslik').textContent = baslik;
  if (bul('durum').textContent !== durum) bul('durum').textContent = durum;
  document.body.classList.toggle('kopuk', kopuk);
}

async function yokla() {
  let bekle = 1500;
  try {
    const cevap = await fetch('/api/durum', { cache: 'no-store', signal: AbortSignal.timeout?.(8000) });
    if (cevap.status === 403) {
      durumYaz(T('Bağlantı kapandı', 'Connection closed'), T('Bilgisayardaki karekodu yeniden okut.', 'Scan the QR code on your computer again.'), true);
      return;
    }
    const veri = await cevap.json();
    kacirilan = 0;
    durumYaz(T('Bilgisayara bağlandın', 'Connected to the computer'), veri.bilgisayar + T('. Aktarım bitene kadar bu sayfa açık kalsın.', '. Keep this page open until the transfer is done.'), false);
    yardimci = veri.yardimci;
    gelenleriCiz(veri.gelenler);
  } catch {
    // Büyük dosya giderken ağ dolu olabilir; tek kaçırılan yoklama kopma sayılmaz.
    if (++kacirilan >= 3 && !suren) {
      durumYaz(T('Bilgisayara ulaşılamıyor', 'Cannot reach the computer'), T('Program açık mı, iki cihaz da aynı ağda mı, bak.', 'Check that the app is open and both devices are on the same network.'), true);
      bekle = 3000;
    }
  }
  setTimeout(yokla, bekle);
}
yokla();
