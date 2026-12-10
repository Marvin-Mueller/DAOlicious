// Mock-up of the cofactor day marks (docs/plans/diary-cofactors.md). Not shipped code: it
// rewrites the live diary page in the browser so the mock-up uses the real tokens and components.
// Render: start the app with demo data (skill check-ui), log a meal on /tagebuch, open it at
// 390 px, set `window.MOCK_STATE` and evaluate this file, e.g. with Playwright
// `page.evaluate(...)`, in light and dark. The UI texts are German on purpose: they are draft
// wording for the locale files, not code strings.
//   day        the timeline: today unmarked, yesterday marked "Alkohol · Stress"
//   sheet      the day sheet with the six chips, two picked
//   complaint  the complaint sheet with the new "Spielte heute noch etwas mit?" fieldset
//   hints      the hints panel with the "Nicht mitgezählt" line
(() => {
const state = window.MOCK_STATE ?? 'day';
const check = '<svg class="icon chip__check" viewBox="0 0 24 24" width="16" height="16" aria-hidden="true" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M5 12l4 4 10-10"></path></svg>';
const marks = ['Alkohol', 'Schmerzmittel', 'Sport', 'Periode', 'Stress', 'Krank'];
const chips = picked => `<div class="chip-choices">${marks.map(m => `
  <label class="chip"><input type="checkbox" class="visually-hidden" ${picked.includes(m) ? 'checked' : ''}/>${check}${m}</label>`).join('')}</div>`;

const row = (day, picked) => picked.length === 0
  ? `<li class="day-row"><button type="button" class="btn btn--quiet day-row__open" aria-label="${day}: spielte noch etwas mit?">+ Spielte noch etwas mit?</button></li>`
  : `<li class="day-row day-row--marked">
      <span class="day-row__marks">${picked.map(m => `<span class="day-row__mark">${m}</span>`).join('')}</span>
      <span class="day-row__note">Zählt nicht für Hinweise</span>
      <button type="button" class="btn btn--quiet day-row__open" aria-label="${day}: Markierung ändern">Ändern</button>
    </li>`;

const lists = [...document.querySelectorAll('.diary-day__list')];
lists.forEach((list, i) => list.insertAdjacentHTML('afterbegin', row(i === 0 ? 'Heute' : 'Gestern', i === 0 ? [] : ['Alkohol', 'Stress'])));
if (lists.length < 2 && lists[0]) {
  // Demo diary with one day only: add yesterday so both row states show.
  const day = lists[0].closest('.diary-day');
  day.insertAdjacentHTML('afterend', `<section class="diary-day"><h2 class="plan-day__title diary-day__title"><span>Gestern</span></h2>
    <ul class="list diary-day__list">${row('Gestern', ['Alkohol', 'Stress'])}
    <li class="diary-item"><span class="diary-item__time">19:30</span><span class="diary-item__body"><span class="diary-item__title">Pasta mit Tomatensauce</span></span></li>
    <li class="diary-item diary-item--complaint"><span class="diary-item__time">22:10</span><span class="diary-item__body"><span class="diary-item__title">Kopfschmerzen</span><span class="diary-item__meta"><span class="diary-strength diary-strength--2">mittel</span></span></span></li>
    </ul></section>`);
}

const sheet = `<div class="sheet mock-sheet" role="dialog" aria-labelledby="mock-day-title">
  <div class="sheet__head"><h2 id="mock-day-title" class="sheet__title">Gestern: Was spielte mit?</h2>
    <button type="button" class="btn btn--quiet">Abbrechen</button></div>
  <fieldset class="field"><legend class="visually-hidden">Was spielte mit?</legend>${chips(['Alkohol', 'Stress'])}</fieldset>
  <p class="hint">Tage mit einer Markierung zählen nicht für Hinweise und Vorschläge. Bei der Periode auch die Tage davor markieren.</p>
  <div class="sheet__actions"><button type="button" class="btn btn--primary btn--block">Speichern</button></div>
</div>`;

const complaint = `<div class="sheet mock-sheet" role="dialog" aria-labelledby="mock-c-title">
  <div class="sheet__head"><h2 id="mock-c-title" class="sheet__title">Beschwerden eintragen</h2>
    <button type="button" class="btn btn--quiet">Abbrechen</button></div>
  <fieldset class="field"><legend class="field__label">Was?</legend><div class="chip-choices">
    ${['Kopfschmerzen', 'Bauchweh', 'Blähungen', 'Übelkeit', 'Haut'].map((c, i) => `<label class="chip"><input type="checkbox" class="visually-hidden" ${i === 0 ? 'checked' : ''}/>${check}${c}</label>`).join('')}</div></fieldset>
  <fieldset class="field"><legend class="field__label">Wie stark?</legend><div class="segmented segmented--fill segmented--radio">
    ${['leicht', 'mittel', 'stark'].map((s, i) => `<label class="segmented__item"><input type="radio" name="mock-s" class="visually-hidden" ${i === 1 ? 'checked' : ''}/>${s}</label>`).join('')}</div></fieldset>
  <fieldset class="field"><legend class="field__label">Spielte heute noch etwas mit? <span class="field__optional">(optional)</span></legend>${chips(['Periode'])}</fieldset>
  <div class="sheet__actions"><button type="button" class="btn btn--primary btn--block">Speichern</button></div>
</div>`;

if (state === 'sheet' || state === 'complaint') {
  document.body.insertAdjacentHTML('beforeend', `<div class="mock-backdrop"></div>${state === 'sheet' ? sheet : complaint}`);
}
if (state === 'hints') {
  const panel = document.querySelector('.diary-hints');
  const body = `<h2 class="section__title">Hinweise</h2>
    <p class="diary-hints__base">Nach 7 von 24 Mahlzeiten kamen Beschwerden.</p>
    <p class="hint diary-hints__left-out">Nicht mitgezählt: 6 Mahlzeiten an 3 Tagen mit Alkohol, Stress oder Ähnlichem.</p>
    <h3 class="diary-hints__title">Vor Beschwerden öfter dabei</h3>
    <ul class="diary-hints__list"><li class="diary-hint"><span class="diary-hint__name">Parmesan</span><span class="diary-hint__count">bei 4 von 5 Mahlzeiten</span></li></ul>`;
  if (panel) panel.innerHTML = body;
  else document.querySelector('.diary__layout').insertAdjacentHTML('afterbegin', `<section class="diary-hints">${body}</section>`);
  document.querySelector('.diary-hints').scrollIntoView({ block: 'start' });
  window.scrollBy(0, -80);
} else if (state === 'day') {
  document.querySelector('.diary__days')?.scrollIntoView({ block: 'start' });
  window.scrollBy(0, -80);
}

const st = document.createElement('style');
st.textContent = `
.day-row{display:flex;flex-wrap:wrap;align-items:center;gap:var(--space-2);padding:var(--space-1) 0;min-height:44px;border-bottom:1px solid var(--color-line)}
.day-row__open{margin-inline-start:auto;min-height:44px;font-size:var(--text-sm)}
.day-row:not(.day-row--marked) .day-row__open{margin-inline-start:0;padding-inline:0}
.day-row__marks{display:flex;flex-wrap:wrap;gap:var(--space-1)}
.day-row__mark{font-size:var(--text-sm);padding:2px var(--space-2);border-radius:var(--radius-pill);background:var(--color-surface-2);color:var(--color-text)}
.day-row__note{font-size:var(--text-sm);color:var(--color-text-2)}
.field__optional{font-weight:normal;color:var(--color-text-2)}
.mock-backdrop{position:fixed;inset:0;background:rgb(0 0 0 / .35);z-index:199}
.mock-sheet{position:fixed;left:0;right:0;bottom:0;max-height:88vh;overflow:auto;z-index:200;display:grid;gap:var(--space-3);margin:0;inset:auto 0 0 0}
`;
document.head.append(st);
})();
