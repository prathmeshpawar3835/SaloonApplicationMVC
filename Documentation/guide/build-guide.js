// Builds Documentation/SalonMitra-User-Manual.pdf from manual-content.js (which reuses guide-content.js) and the screenshots in ./img.
//   1. Capture screenshots:  GUIDE=1 dotnet test tests/SalonMitra.UITests --filter GuideCaptureTests
//      then copy artifacts/guide/img/* to Documentation/guide/img and artifacts/guide/capture.json here.
//   2. node Documentation/guide/build-guide.js
// The PDF is printed by Microsoft Edge in headless mode, so no other tool is needed.
const fs = require('fs'), path = require('path'), { execFileSync } = require('child_process');
const here = __dirname;
const content = require('./manual-content.js');
const capture = Object.fromEntries(JSON.parse(fs.readFileSync(path.join(here, 'capture.json'), 'utf8')).map(s => [s.Key, s]));
const esc = s => String(s).replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;');
const list = (items, tag = 'ul') => items.length ? `<${tag}>${items.map(i => `<li>${esc(i)}</li>`).join('')}</${tag}>` : '';
const chips = items => items.map(i => `<span class="chip">${esc(i)}</span>`).join('');

let counter = 0, toc = [], missing = [];
function screenHtml(s, partNo) {
  counter++;
  // Owner pictures are saved as role plus address, so /Owner/X is Owner_Owner_X.
  const key = [s.key, s.key.replace(/^Owner_/, 'Owner_Owner_'), 'Owner_' + s.key].find(k => fs.existsSync(path.join(here, 'img', k + '.jpg'))) || s.key;
  s = { ...s, key };
  const c = capture[s.key];
  const hasImg = fs.existsSync(path.join(here, 'img', s.key + '.jpg'));
  const buttons = c ? c.Buttons.filter(b => b.length > 1).slice(0, 18) : [];
  const fields = c ? c.Fields : [];
  const columns = fields.filter(f => /^[A-Z0-9 /\u2019'.-]{2,}$/.test(f) && f === f.toUpperCase() && /[A-Z]/.test(f)).map(f => f.charAt(0) + f.slice(1).toLowerCase());
  const labels = fields.filter(f => !columns.includes(f.charAt(0) + f.slice(1).toLowerCase()) && !/^Search:/.test(f) && !/^\d+$/.test(f)).slice(0, 20);
  const searches = fields.filter(f => /^Search:/.test(f)).map(f => f.replace('Search: ', '')).slice(0, 6);
  if (!hasImg) missing.push(s.key);
  const id = `s${counter}`;
  toc.push({ id, no: `${partNo}.${counter}`, title: s.title || (c && c.Title) || s.path, part: partNo });
  return `<section class="screen" id="${id}">
  <h3><span class="no">${counter}</span> ${esc(s.title || (c && c.Title) || s.path)}</h3>
  <div class="meta"><b>Who:</b> ${esc(s.who)} &nbsp;·&nbsp; <b>Address:</b> <code>${esc(s.path)}</code></div>
  <p class="purpose">${esc(s.purpose)}</p>
  ${hasImg ? `<figure><img src="img/${s.key}.jpg" alt="${esc(s.title)}"><figcaption>Figure ${counter}. ${esc(s.purpose)}</figcaption></figure>` : ''}
  <div class="cols"><div class="steps"><h4>Step by step</h4>${list(s.steps, 'ol')}</div>
  <div class="onscreen"><h4>On this screen</h4>
    ${buttons.length ? `<p class="lbl">Buttons and links</p><p>${chips(buttons)}</p>` : ''}
    ${labels.length ? `<p class="lbl">Fields and labels</p><p>${chips(labels)}</p>` : ''}
    ${columns.length ? `<p class="lbl">Table columns</p><p>${chips(columns.slice(0, 10))}</p>` : ''}
    ${searches.length ? `<p class="lbl">Type here</p><p>${chips(searches)}</p>` : ''}
    ${!c ? '<p class="muted">Same layout as the desktop screen, narrower.</p>' : ''}
  </div></div>
  ${s.details && s.details.length ? `<div class="fields"><h4>Fields, buttons and words explained</h4><table class="ref">${s.details.map(([a, b]) => `<tr><td><b>${esc(a)}</b></td><td>${esc(b)}</td></tr>`).join('')}</table></div>` : ''}
  ${s.tips.length ? `<div class="tip"><b>Good to know</b>${list(s.tips)}</div>` : ''}
</section>`;
}

let body = '';
let partNo = 0, groupNo = 0;
for (const part of content.parts) {
  partNo++;
  const partToc = { id: part.id, title: part.title, kids: [] };
  toc.push({ part: true, id: part.id, title: part.title });
  body += `<div class="part" id="${part.id}"><h2>${esc(part.title)}</h2><p class="intro">${esc(part.intro)}</p></div>`;
  const groups = part.groups || [{ name: null, screens: part.screens }];
  for (const g of groups) {
    if (g.name) {
      const gid = 'g' + (++groupNo);
      toc.push({ group: true, id: gid, title: g.name });
      body += `<div class="module" id="${gid}"><h2 class="group">${esc(g.name)}</h2><div class="meta"><b>Menu:</b> ${esc(g.menu)}</div><p>${esc(g.about)}</p>` +
        (g.flow && g.flow.length ? `<h4>How the work flows</h4><div class="flow">${g.flow.map((f, i) => `<span class="box"><i>${i + 1}</i>${esc(f)}</span>`).join('<span class="arrow">→</span>')}</div>` : '') +
        `<h4>Screens in this module</h4><p>${chips(g.screens.map(x => x.title || ([x.key, x.key.replace(/^Owner_/, 'Owner_Owner_'), 'Owner_' + x.key].map(k => capture[k]).find(Boolean) || {}).Title || x.path))}</p></div>`;
    }
    for (const s of g.screens) body += screenHtml(s, partNo);
  }
  if (part.check) body += `<div class="check"><h4>Check yourself</h4><table>${part.check.map(([q, a]) => `<tr><td class="q">${esc(q)}</td><td>${esc(a)}</td></tr>`).join('')}</table></div>`;
}

const tocHtml = toc.map(t => t.part
  ? `<li class="tp"><a href="#${t.id}">${esc(t.title)}</a></li>`
  : t.group ? `<li class="tg"><a href="#${t.id}">${esc(t.title)}</a></li>` : `<li><a href="#${t.id}">${esc(t.no.split('.')[1])}. ${esc(t.title)}</a></li>`).join('');

const reportsHtml = `<table class="ref"><tr><th>Group</th><th>Reports</th></tr>${content.reports.map(([g, r]) => `<tr><td><b>${esc(g)}</b></td><td>${esc(r)}</td></tr>`).join('')}</table>`;
const dayHtml = `<table class="ref"><tr><th>#</th><th>Do this</th><th>Where</th><th>You should see</th></tr>${content.firstDay.map((r, i) => `<tr><td>${i + 1}</td><td>${esc(r[0])}</td><td>${esc(r[1])}</td><td>${esc(r[2])}</td></tr>`).join('')}</table>`;
const glossaryHtml = `<table class="ref"><tr><th>Word</th><th>Meaning</th></tr>${content.glossary.map(([w, m]) => `<tr><td><b>${esc(w)}</b></td><td>${esc(m)}</td></tr>`).join('')}</table>`;

const html = `<!DOCTYPE html><html lang="en"><head><meta charset="utf-8"><title>SalonMitra User Manual</title><style>
@page { size: A4; margin: 15mm 13mm 17mm; @bottom-center { content: "SalonMitra user manual · page " counter(page); font: 8pt Segoe UI, Arial, sans-serif; color: #777; } }
@page :first { @bottom-center { content: ""; } }
* { box-sizing: border-box; }
body { font: 10pt/1.45 "Segoe UI", Arial, sans-serif; color: #1d2330; margin: 0; }
h1, h2, h3, h4 { font-family: "Segoe UI", Arial, sans-serif; margin: 0; }
.cover { height: 255mm; display: flex; flex-direction: column; justify-content: center; align-items: center; text-align: center; page-break-after: always; background: linear-gradient(160deg,#f4f0fd,#e3daf8); border-radius: 6px; }
.cover .logo { width: 70px; height: 70px; border-radius: 16px; background: #7c5cd6; margin-bottom: 18px; }
.cover h1 { font-size: 34pt; letter-spacing: .5px; } .cover .tag { font-size: 13pt; color: #5b4a8a; margin: 6px 0 28px; }
.cover .sub { font-size: 15pt; } .cover .small { margin-top: 40px; color: #5b4a8a; font-size: 9.5pt; max-width: 120mm; }
h2 { font-size: 19pt; border-bottom: 3px solid #7c5cd6; padding-bottom: 4px; margin: 0 0 10px; }
h2.group { font-size: 14pt; margin: 18px 0 8px; border-bottom: 1px solid #d8cdb6; color: #3b2a78; }
.part { page-break-before: always; margin-bottom: 8px; } .intro { color: #444; }
.screen { page-break-before: always; padding-top: 2px; }
.screen h3 { font-size: 14pt; margin-bottom: 2px; } .no { display: inline-block; background: #1d2330; color: #fff; border-radius: 4px; padding: 0 7px; font-size: 11pt; margin-right: 4px; }
.meta { font-size: 8.8pt; color: #555; margin-bottom: 4px; } code { background: #f3eee2; padding: 0 4px; border-radius: 3px; font-size: 8.6pt; }
.purpose { margin: 4px 0 6px; font-weight: 600; }
figure { margin: 4px 0 8px; } figure img { width: 100%; max-height: 118mm; object-fit: contain; object-position: top left; border: 1px solid #cfc7b3; border-radius: 4px; display: block; background: #fff; }
figcaption { font-size: 8pt; color: #777; margin-top: 2px; }
.cols { display: flex; gap: 12px; align-items: flex-start; } .steps { flex: 1.35; } .onscreen { flex: 1; background: #f6f3fd; border: 1px solid #e0d8f5; border-radius: 6px; padding: 6px 9px; }
h4 { font-size: 10.5pt; color: #3b2a78; margin: 2px 0 4px; } ol, ul { margin: 0 0 4px 18px; padding: 0; } li { margin: 0 0 3px; }
.lbl { font-size: 7.8pt; text-transform: uppercase; letter-spacing: .08em; color: #6b5aa8; margin: 5px 0 1px; font-weight: 700; } .onscreen p { margin: 0 0 2px; }
.chip { display: inline-block; font-size: 8pt; background: #fff; border: 1px solid #d5ccf0; border-radius: 10px; padding: 0 6px; margin: 0 2px 3px 0; line-height: 1.5; }
.tip { background: #eef6ee; border-left: 4px solid #4f9d5b; padding: 5px 10px; margin-top: 8px; border-radius: 3px; } .tip ul { margin-bottom: 0; } .muted { color: #888; }
.check { background: #fff8e6; border: 1px solid #ecd9a6; border-radius: 6px; padding: 8px 12px; margin-top: 14px; page-break-before: always; } .check .q { width: 42%; font-weight: 600; padding-right: 10px; }
table { border-collapse: collapse; width: 100%; } td, th { padding: 4px 7px; vertical-align: top; text-align: left; }
.ref th { background: #1d2330; color: #fff; font-size: 9pt; } .ref td { border-bottom: 1px solid #e6dfcd; font-size: 9.3pt; }
.toc { page-break-after: always; } .toc ol { columns: 2; column-gap: 16px; list-style: none; margin: 0; } .toc li { margin: 0; font-size: 9pt; break-inside: avoid; } .toc a { color: #1d2330; text-decoration: none; } .toc li.tp { margin-top: 7px; font-weight: 700; font-size: 10pt; color: #5b3fa8; }
.how { page-break-after: always; } .how h3 { margin: 10px 0 3px; font-size: 12pt; }
.page { page-break-before: always; }
.module { page-break-before: always; } .part + .module { page-break-before: auto; }
.flow { display: flex; flex-wrap: wrap; align-items: center; gap: 6px; margin: 6px 0 14px; } .box { border: 1.5px solid #7c5cd6; background: #f6f3fd; border-radius: 8px; padding: 6px 10px; font-weight: 600; font-size: 9.5pt; break-inside: avoid; } .box i { font-style: normal; background: #5b3fa8; color: #fff; border-radius: 50%; display: inline-block; width: 17px; height: 17px; line-height: 17px; text-align: center; font-size: 8pt; margin-right: 5px; } .arrow { color: #7c5cd6; font-weight: 700; }
.fields { margin-top: 8px; }
.toc li.tg { font-weight: 600; margin-top: 3px; } .toc li.tg ~ li:not(.tp):not(.tg) { padding-left: 8px; }
</style></head><body>
<div class="cover"><div class="logo"></div><h1>SalonMitra</h1><div class="tag">Style. Manage. Grow.</div><div class="sub">Complete user manual</div>
<div class="small">Screen by screen, with real pictures of every view for salon owners, staff, customers and the platform team. The management screens, sign-in and booking pages can be shown in English, Marathi or Hindi. The newer online shop is in English.</div>
<div class="small">Screenshots are taken from the demonstration data (Glow Studio). Your salon's names and figures will differ.</div></div>

<div class="how"><h2>How to use this manual</h2>
<h3>Who reads what</h3><ul><li><b>Salon owner and reception:</b> Parts 1 and 2, then the first-day exercise in Part 7.</li><li><b>Staff member:</b> Parts 1 and 3.</li><li><b>Customer:</b> Parts 4 and 5.</li><li><b>Platform admin:</b> Parts 1 and 6.</li></ul>
<h3>How each screen is explained</h3><ul><li>The picture shows the whole screen as it looks on a computer.</li><li>Each module starts with its menu name, what it is for and a <b>flow</b> showing the order of work.</li><li><b>Step by step</b> is the order to follow for the common job on that screen.</li><li><b>On this screen</b> lists the actual buttons, fields and table columns, so you can find them.</li><li><b>Good to know</b> are rules and warnings worth remembering.</li></ul>
<h3>Learning path</h3><ol><li>Read Part 1 once (about 10 minutes).</li><li>Do the <b>First-day exercise</b> in Part 7 on a practice salon. Each row tells you where to go and what you should see.</li><li>Work through your own part, then answer the <b>Check yourself</b> questions at its end.</li><li>Keep Part 7's reference pages (reports, glossary, problems) open while you work.</li></ol>
<h3>Practice safely</h3><p>Use the demonstration salon or a new test salon, not your live data. While payments and messages are in test mode they are clearly labelled and nothing real is charged or sent.</p>
<h3>Conventions</h3><p>Words in <b>bold</b> or in boxes are the exact names on the screen. An address such as <code>/Appointments</code> is the end of the web address of that screen.</p></div>

<div class="toc"><h2>Contents</h2><ol>${tocHtml}</ol></div>

${body}

<div class="part"><h2>Part 7. Reference and learning exercises</h2><p class="intro">Pages to keep open while you learn.</p></div>
<div class="page"><h3>First-day exercise for a salon owner</h3><p>Do these in order on a practice salon. It takes about an hour and touches every main area.</p>${dayHtml}</div>
<div class="page"><h3>The 42 reports</h3><p>Open Reports, choose the report, the dates and the branch, then press Show. Every report can be exported to Excel or PDF or printed.</p>${reportsHtml}</div>
<div class="page"><h3>Glossary</h3>${glossaryHtml}
<h3 style="margin-top:14px">When something does not work</h3><table class="ref"><tr><th>Problem</th><th>What to do</th></tr>
<tr><td>A time I want is not offered</td><td>It is outside opening hours or the stylist's shift, already taken, or the stylist is on leave. Try another day or person.</td></tr>
<tr><td>"Not in your plan" or "Subscription expired"</td><td>Owner: open Subscription and renew or change plan. Records stay readable.</td></tr>
<tr><td>I cannot open a screen</td><td>Staff see only the screens the owner allowed. Ask the owner to change your permissions under Staff.</td></tr>
<tr><td>Forgot my password</td><td>Use Forgot password; otherwise the owner (for staff) or platform admin (for owners) sets a temporary one.</td></tr>
<tr><td>A message or payment looks fake</td><td>The system is in test mode. The platform admin switches the mode in Gateway and messaging.</td></tr>
<tr><td>A page shows English words in Marathi or Hindi</td><td>Names you typed (customers, services) stay as typed. Anything else: tell support so the translation can be added.</td></tr>
<tr><td>Stock is wrong</td><td>Use Stock count and use. The difference is saved as a correction in the Stock ledger.</td></tr></table></div>
</body></html>`;

fs.writeFileSync(path.join(here, 'guide.html'), html);
const out = path.resolve(here, '..', 'SalonMitra-User-Manual.pdf');
const edge = ['C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe', 'C:/Program Files/Microsoft/Edge/Application/msedge.exe'].find(fs.existsSync);
if (!edge) throw new Error('Microsoft Edge not found');
const profile = fs.mkdtempSync(path.join(require('os').tmpdir(), 'sm-guide-edge-'));
if (fs.existsSync(out)) fs.rmSync(out);
execFileSync(edge, ['--headless=new', '--disable-gpu', `--user-data-dir=${profile}`, '--no-pdf-header-footer', `--print-to-pdf=${out}`, 'file:///' + path.join(here, 'guide.html').replace(/\\/g, '/')], { stdio: 'inherit', timeout: 240000 });
const nap = () => Atomics.wait(new Int32Array(new SharedArrayBuffer(4)), 0, 0, 2000);
let size = -1;
for (let i = 0; i < 150; i++) { nap(); const now = fs.existsSync(out) ? fs.statSync(out).size : 0; if (now > 0 && now === size) break; size = now; }
if (missing.length) console.log('Screens without a picture:', missing.join(', '));
console.log('Wrote', out, (fs.statSync(out).size / 1048576).toFixed(1) + ' MB,', counter, 'screens');
