'use strict';

// Sayfa telefonun diliyle açılır: Türkçe değilse İngilizce.
const turkce = /^tr/i.test(navigator.language);

function T(tr, en) { return turkce ? tr : en; }

// Türkçe metin HTML'in içinde, İngilizcesi yanındaki data-en özelliğinde durur.
if (!turkce) {
  document.documentElement.lang = 'en';
  for (const e of document.querySelectorAll('[data-en]')) e.textContent = e.dataset.en;
  for (const e of document.querySelectorAll('[data-en-yer]')) e.placeholder = e.dataset.enYer;
  for (const e of document.querySelectorAll('[data-en-etiket]')) e.setAttribute('aria-label', e.dataset.enEtiket);
}
