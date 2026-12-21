namespace Cueline.Cli.Commands;

/// <summary>
/// The style, the frame and the script of the page <c>cueline index</c> writes. Every colour and font
/// is a <c>--cueline-*</c> variable with Cueline's own value after it, so a brand sets the variables
/// and the page follows: <c>--cueline-background</c>, <c>--cueline-surface</c>, <c>--cueline-text</c>,
/// <c>--cueline-muted</c>, <c>--cueline-accent</c>, <c>--cueline-font-heading</c>,
/// <c>--cueline-font-body</c> and <c>--cueline-logo</c> (a <c>url(...)</c>).
/// <para>
/// The script reads the data written into the page and nothing else: no request, so the page works
/// opened from the disk. A film opens at a step through the media fragment <c>#t=</c> and, where a
/// browser ignores that, by setting the time once the film is loaded.
/// </para>
/// </summary>
internal static class IndexAssets
{
    /// <summary>The page's own style.</summary>
    public const string Css = """
        *{box-sizing:border-box}
        body.cueline-index{margin:0;background:var(--cueline-background,#f5f6f8);color:var(--cueline-text,#1c2230);font-family:var(--cueline-font-body,system-ui,-apple-system,"Segoe UI",Roboto,sans-serif);line-height:1.5}
        .cueline-index h1,.cueline-index h2,.cueline-index h3,.cueline-index h4{font-family:var(--cueline-font-heading,inherit);line-height:1.25}
        .ci-header{display:flex;gap:1rem;align-items:center;padding:1.5rem 2rem;background:var(--cueline-surface,#fff);border-bottom:1px solid rgba(0,0,0,.08)}
        .ci-logo{width:56px;height:56px;flex:none;background:var(--cueline-logo,none) center/contain no-repeat}
        .ci-logo[hidden],[hidden]{display:none!important}
        .ci-heading{flex:1;min-width:0}
        .ci-heading h1{margin:0;font-size:1.75rem}
        .ci-intro{margin:.25rem 0 0;color:var(--cueline-muted,#5b6475)}
        .ci-langs,.ci-tabs,.ci-sub{display:flex;flex-wrap:wrap;gap:.5rem}
        .ci-langs button,.ci-tabs button,.ci-sub button{font:inherit;padding:.35rem .9rem;border:1px solid var(--cueline-accent,#2557d6);border-radius:999px;background:transparent;color:var(--cueline-accent,#2557d6);cursor:pointer}
        .ci-langs button.ci-active,.ci-tabs button.ci-active,.ci-sub button.ci-active{background:var(--cueline-accent,#2557d6);color:var(--cueline-surface,#fff)}
        .ci-search{padding:1rem 2rem 0}
        .ci-search input{width:100%;max-width:42rem;padding:.6rem .9rem;font:inherit;color:inherit;border:1px solid rgba(0,0,0,.2);border-radius:.5rem;background:var(--cueline-surface,#fff)}
        .ci-tabs{padding:1rem 2rem 0}
        .ci-main{padding:0 2rem 3rem}
        .ci-sub{margin:1rem 0}
        .ci-tab-intro{color:var(--cueline-muted,#5b6475);max-width:60rem}
        .ci-grid{display:grid;grid-template-columns:repeat(auto-fill,minmax(240px,1fr));gap:1.25rem;margin-top:1rem}
        .ci-card{display:flex;flex-direction:column;text-align:left;padding:0;border:0;border-radius:.75rem;overflow:hidden;background:var(--cueline-surface,#fff);color:inherit;font:inherit;cursor:pointer;box-shadow:0 1px 3px rgba(0,0,0,.12)}
        .ci-card:hover,.ci-card:focus-visible{outline:2px solid var(--cueline-accent,#2557d6)}
        .ci-card[disabled]{cursor:default;opacity:.6}
        .ci-thumb{display:block;width:100%;aspect-ratio:16/9;object-fit:cover;background:var(--cueline-muted,#5b6475)}
        .ci-card-body{padding:.75rem 1rem}
        .ci-number{color:var(--cueline-accent,#2557d6);font-weight:600;margin-right:.4rem}
        .ci-note{color:var(--cueline-muted,#5b6475);font-size:.875rem}
        .ci-card-foot{display:flex;justify-content:space-between;gap:.75rem}
        .ci-group{background:var(--cueline-surface,#fff);border-radius:.75rem;padding:1rem 1.25rem;margin:1rem 0;box-shadow:0 1px 3px rgba(0,0,0,.08)}
        .ci-group h3{margin:.25rem 0 .5rem}
        .ci-group h4{margin:1rem 0 .4rem;font-size:.95rem}
        .ci-links,.ci-files{display:flex;flex-wrap:wrap;gap:.5rem;list-style:none;margin:0;padding:0}
        .ci-links a,.ci-files a{display:inline-flex;flex-direction:column;gap:.25rem;color:var(--cueline-accent,#2557d6)}
        .ci-files img,.ci-poster{max-width:220px;border-radius:.4rem;border:1px solid rgba(0,0,0,.1)}
        .ci-steps{list-style:none;margin:0;padding:0;display:grid;gap:1rem}
        .ci-step{display:grid;grid-template-columns:minmax(0,240px) 1fr;gap:1rem;align-items:start}
        .ci-step img{width:100%;border-radius:.4rem;border:1px solid rgba(0,0,0,.1)}
        .ci-step p{margin:.25rem 0}
        .ci-folder{display:inline-block;margin:.25rem 0 .5rem;font-size:.9em;color:var(--cueline-accent,#2557d6)}
        .ci-link{font:inherit;color:var(--cueline-accent,#2557d6);background:none;border:0;padding:0;cursor:pointer;text-align:left}
        .ci-link[disabled]{color:inherit;cursor:default}
        .ci-hits{margin:.5rem 0 0;padding-left:1.25rem}
        .ci-hits li{margin:.5rem 0}
        .ci-hits p{margin:.15rem 0;color:var(--cueline-muted,#5b6475)}
        .ci-empty{color:var(--cueline-muted,#5b6475)}
        .cueline-index mark{background:var(--cueline-accent,#2557d6);color:var(--cueline-surface,#fff);border-radius:.2em;padding:0 .1em}
        .ci-player{width:min(1100px,95vw);padding:0;border:0;border-radius:.75rem;background:var(--cueline-surface,#fff);color:inherit}
        .ci-player::backdrop{background:rgba(0,0,0,.65)}
        .ci-player-bar{display:flex;justify-content:space-between;align-items:center;gap:1rem;padding:.75rem 1rem}
        .ci-player-bar h2{margin:0;font-size:1.1rem}
        .ci-player video{display:block;width:100%;max-height:70vh;background:#000}
        .ci-player ol{max-height:25vh;overflow:auto;margin:0;padding:.5rem 1rem 1rem 2.5rem}
        @media (max-width:640px){.ci-header,.ci-search,.ci-tabs,.ci-main{padding-left:1rem;padding-right:1rem}.ci-step{grid-template-columns:1fr}}

        """;

    /// <summary>The frame the script fills.</summary>
    public const string Body = """
        <header class="ci-header">
          <div class="ci-logo" id="ci-logo" aria-hidden="true" hidden></div>
          <div class="ci-heading"><h1 id="ci-title"></h1><p class="ci-intro" id="ci-intro" hidden></p></div>
          <nav class="ci-langs" id="ci-langs"></nav>
        </header>
        <div class="ci-search" id="ci-search" hidden><input type="search" id="ci-q" autocomplete="off"></div>
        <nav class="ci-tabs" id="ci-tabs" role="tablist"></nav>
        <main class="ci-main" id="ci-main"></main>
        <dialog class="ci-player" id="ci-player">
          <div class="ci-player-bar"><h2 id="ci-player-title"></h2><button type="button" class="ci-link" id="ci-close"></button></div>
          <video id="ci-video" controls preload="metadata" playsinline></video>
          <ol id="ci-chapters"></ol>
        </dialog>
        <noscript><p class="ci-main">This page lists the films with JavaScript, which is switched off.</p></noscript>

        """;

    /// <summary>The script that draws the page from its data.</summary>
    public const string Script = """
        (() => {
        'use strict';
        const D = JSON.parse(document.getElementById('cueline-index-data').textContent);
        const WORDS = {
          en: { films: 'Films', materials: 'Materials', search: 'Search titles, chapters and narration', none: 'Nothing found.', noFilms: 'No films yet.', subtitles: 'Subtitles', variants: 'Variants', formats: 'Formats', frames: 'Steps', poster: 'Poster', guide: 'Guide', folder: 'Open folder', step: 'Step', close: 'Close', other: 'Other films', title: 'Films', made: 'Made on' },
          pl: { films: 'Filmy', materials: 'Materiały', search: 'Szukaj w tytułach, rozdziałach i narracji', none: 'Nic nie znaleziono.', noFilms: 'Nie ma jeszcze filmów.', subtitles: 'Napisy', variants: 'Warianty', formats: 'Formaty', frames: 'Kroki', poster: 'Plakat', guide: 'Przewodnik', folder: 'Otwórz folder', step: 'Krok', close: 'Zamknij', other: 'Pozostałe filmy', title: 'Filmy', made: 'Nagrany' }
        };
        const $ = id => document.getElementById(id);
        let lang = D.languages[0] || 'en';
        let tab = 0;
        let query = '';
        const sub = {};

        function h(tag, props, ...kids) {
          const e = document.createElement(tag);
          for (const [k, v] of Object.entries(props || {})) {
            if (v === null || v === undefined || v === false) continue;
            if (k === 'class') e.className = v;
            else if (k.startsWith('on')) e.addEventListener(k.slice(2), v);
            else e.setAttribute(k, v === true ? '' : v);
          }
          for (const kid of kids.flat()) {
            if (kid === null || kid === undefined || kid === false) continue;
            e.append(kid instanceof Node ? kid : document.createTextNode(String(kid)));
          }
          return e;
        }
        const w = k => (WORDS[lang] || WORDS.en)[k] || WORDS.en[k];
        function pick(map) {
          if (!map) return '';
          return map[lang] || map[D.languages.find(l => map[l])] || Object.values(map)[0] || '';
        }
        // The day a film was made, in the page's language: "2026-11-27" reads "27 lis 2026" in Polish.
        function day(iso) {
          const [y, m, d] = iso.split('-').map(Number);
          return new Date(y, m - 1, d).toLocaleDateString(lang, { year: 'numeric', month: 'short', day: 'numeric' });
        }
        function time(ms) {
          const s = Math.floor((ms || 0) / 1000);
          return Math.floor(s / 60) + ':' + String(s % 60).padStart(2, '0');
        }
        function version(film) {
          return film.languages[lang] || film.languages[D.languages.find(l => film.languages[l])] || Object.values(film.languages)[0];
        }
        const tabName = t => pick(t.title) || t.name || w('other');
        const named = (f, v) => [f.number ? h('span', { class: 'ci-number' }, f.number) : null, v.title || f.slug];
        const fold = s => (s || '').toLocaleLowerCase().normalize('NFD').replace(/[̀-ͯ]/g, '');

        function render() {
          document.documentElement.lang = lang;
          const title = pick(D.title) || D.name || w('title');
          document.title = title;
          $('ci-title').textContent = title;
          $('ci-intro').textContent = pick(D.intro);
          $('ci-intro').hidden = !pick(D.intro);
          const logo = getComputedStyle(document.body).getPropertyValue('--cueline-logo').trim();
          $('ci-logo').hidden = !logo || logo === 'none';

          const langs = $('ci-langs');
          langs.replaceChildren();
          if (D.languages.length > 1)
            for (const l of D.languages)
              langs.append(h('button', { type: 'button', class: l === lang ? 'ci-active' : null, 'aria-pressed': String(l === lang), onclick: () => { lang = l; render(); } }, l.toUpperCase()));

          $('ci-search').hidden = !D.search;
          $('ci-q').placeholder = w('search');
          $('ci-q').setAttribute('aria-label', w('search'));

          const tabs = $('ci-tabs');
          tabs.replaceChildren();
          tabs.hidden = D.tabs.length < 2 || !!query;
          D.tabs.forEach((t, i) => tabs.append(h('button', { type: 'button', role: 'tab', 'aria-selected': String(i === tab), class: i === tab ? 'ci-active' : null, onclick: () => { tab = i; render(); } }, tabName(t))));

          const main = $('ci-main');
          main.replaceChildren();
          if (query.trim()) { main.append(results()); return; }
          const t = D.tabs[tab];
          if (!t) { main.append(h('p', { class: 'ci-empty' }, w('noFilms'))); return; }
          if (pick(t.intro)) main.append(h('p', { class: 'ci-tab-intro' }, pick(t.intro)));
          const subs = t.show.films ? ['films', 'materials'] : ['materials'];
          const at = subs.includes(sub[tab]) ? sub[tab] : subs[0];
          if (subs.length > 1)
            main.append(h('div', { class: 'ci-sub', role: 'tablist' }, subs.map(s => h('button', { type: 'button', role: 'tab', 'aria-selected': String(s === at), class: s === at ? 'ci-active' : null, onclick: () => { sub[tab] = s; render(); } }, w(s)))));
          main.append(at === 'films' ? films(t) : materials(t));
        }

        // Without a poster a card shows its film, at the first step: past the opening video and card.
        function firstStep(v) {
          const at = (v.steps || []).map(s => s.startMs).find(ms => ms !== null && ms !== undefined);
          return ((at || 0) / 1000 + 0.5).toFixed(1);
        }

        function films(t) {
          if (!t.films.length) return h('p', { class: 'ci-empty' }, w('noFilms'));
          return h('div', { class: 'ci-grid' }, t.films.map(f => {
            const v = version(f);
            const note = [v.durationMs ? time(v.durationMs) : null, v.language !== lang ? v.language.toUpperCase() : null].filter(Boolean).join(' · ');
            const made = v.made ? h('span', { class: 'ci-made', title: w('made') }, day(v.made)) : null;
            return h('button', { type: 'button', class: 'ci-card', disabled: !v.film, onclick: () => play(f, v, 0) },
              v.poster ? h('img', { class: 'ci-thumb', src: v.poster, alt: '', loading: 'lazy' }) : v.film ? h('video', { class: 'ci-thumb', src: v.film + '#t=' + firstStep(v), muted: true, preload: 'metadata', tabindex: '-1' }) : h('div', { class: 'ci-thumb' }),
              h('div', { class: 'ci-card-body' }, h('div', null, named(f, v)), note || made ? h('div', { class: 'ci-note ci-card-foot' }, h('span', null, note), made) : null));
          }));
        }

        function materials(t) {
          const out = h('div');
          for (const f of t.films) {
            const v = version(f);
            const group = h('section', { class: 'ci-group', id: 'film-' + f.slug }, h('h3', null, named(f, v)),
              t.show.folders && v.folder ? h('a', { class: 'ci-folder', href: v.folder }, w('folder')) : null);
            const links = (label, items) => {
              if (items && items.length)
                group.append(h('h4', null, label), h('ul', { class: 'ci-links' }, items.map(i => h('li', null, h('a', { href: i.url }, i.name)))));
            };
            if (v.poster) group.append(h('h4', null, w('poster')), h('a', { href: v.poster }, h('img', { class: 'ci-poster', src: v.poster, alt: '', loading: 'lazy' })));
            links(w('variants'), v.variants);
            links(w('formats'), v.formats);
            links(w('subtitles'), v.subtitles);
            if (v.guide) links(w('guide'), [{ name: w('guide'), url: v.guide }]);
            if (t.show.frames && v.steps.length)
              group.append(h('h4', null, w('frames')), h('ol', { class: 'ci-steps' }, v.steps.map(s => h('li', { class: 'ci-step', id: 'film-' + f.slug + '-' + s.n },
                s.frame ? h('a', { href: s.frame }, h('img', { src: s.frame, alt: s.chapter || '', loading: 'lazy' })) : h('div'),
                h('div', null,
                  h('div', { class: 'ci-note' }, w('step') + ' ' + s.n, s.startMs !== null && s.startMs !== undefined && v.film ? [' · ', h('button', { type: 'button', class: 'ci-link', onclick: () => play(f, v, s.startMs) }, time(s.startMs))] : null),
                  s.chapter ? h('strong', null, s.chapter) : null,
                  (s.narration || []).map(p => h('p', null, p)))))));
            out.append(group);
          }
          for (const x of t.extra)
            out.append(h('section', { class: 'ci-group' }, h('h3', null, pick(x.title) || x.folder),
              t.show.folders && x.open ? h('a', { class: 'ci-folder', href: x.open }, w('folder')) : null,
              x.files.length
                ? h('ul', { class: 'ci-files' }, x.files.map(file => h('li', null, h('a', { href: file.url }, /\.(png|jpe?g|gif|webp|avif|svg)$/i.test(file.name) ? h('img', { src: file.url, alt: '', loading: 'lazy' }) : null, file.name))))
                : h('p', { class: 'ci-empty' }, '—')));
          if (!out.children.length) out.append(h('p', { class: 'ci-empty' }, w('noFilms')));
          return out;
        }

        function marked(text, words) {
          const parts = words.map(x => x.replace(/[.*+?^${}()|[\]\\]/g, '\\$&')).filter(Boolean);
          if (!parts.length) return [text];
          return text.split(new RegExp('(' + parts.join('|') + ')', 'gi')).map((piece, i) => i % 2 ? h('mark', null, piece) : piece);
        }

        function results() {
          const words = fold(query).split(/\s+/).filter(Boolean);
          const raw = query.trim().split(/\s+/).filter(Boolean);
          const has = text => { const t = fold(text); return words.every(x => t.includes(x)); };
          const box = h('div');
          D.tabs.forEach(t => {
            for (const f of t.films) {
              const v = version(f);
              const head = [f.number, f.slug, v.title, ...Object.entries(f.meta || {}).flat()].join(' ');
              const steps = v.steps.filter(s => {
                const body = fold([s.chapter, ...(s.narration || [])].join(' '));
                const all = fold(head) + ' ' + body;
                return words.every(x => all.includes(x)) && words.some(x => body.includes(x));
              });
              if (!has(head) && !steps.length) continue;
              const group = h('section', { class: 'ci-group' },
                h('h3', null, h('button', { type: 'button', class: 'ci-link', disabled: !v.film, onclick: () => play(f, v, 0) }, named(f, v))),
                D.tabs.length > 1 ? h('div', { class: 'ci-note' }, tabName(t)) : null);
              if (steps.length)
                group.append(h('ol', { class: 'ci-hits' }, steps.map(s => {
                  const said = (s.narration || []).find(p => words.some(x => fold(p).includes(x))) || '';
                  const at = s.startMs !== null && s.startMs !== undefined;
                  return h('li', null,
                    h('button', { type: 'button', class: 'ci-link', disabled: !v.film || !at, onclick: () => play(f, v, s.startMs) },
                      h('span', { class: 'ci-note' }, w('step') + ' ' + s.n + (at ? ' · ' + time(s.startMs) : '') + ' '),
                      s.chapter ? h('strong', null, marked(s.chapter, raw)) : null),
                    said ? h('p', null, marked(said, raw)) : null);
                })));
              box.append(group);
            }
          });
          if (!box.children.length) box.append(h('p', { class: 'ci-empty' }, w('none')));
          return box;
        }

        function play(f, v, ms) {
          if (!v.film) return;
          const dialog = $('ci-player');
          const video = $('ci-video');
          const seconds = Math.max(0, (ms || 0) / 1000);
          $('ci-player-title').replaceChildren(...named(f, v).filter(Boolean).map(n => n instanceof Node ? n : document.createTextNode(n)));
          video.replaceChildren();
          video.src = v.film + (seconds > 0 ? '#t=' + seconds.toFixed(2) : '');
          const vtt = (v.subtitles || []).find(s => /\.vtt$/i.test(s.url));
          if (vtt) video.append(h('track', { kind: 'subtitles', src: vtt.url, srclang: v.language, label: v.language.toUpperCase(), default: true }));
          video.addEventListener('loadedmetadata', () => {
            if (Math.abs(video.currentTime - seconds) > 0.5) video.currentTime = seconds;
            video.play().catch(() => {});
          }, { once: true });
          const chapters = $('ci-chapters');
          chapters.replaceChildren(...v.steps.filter(s => s.chapter && s.startMs !== null && s.startMs !== undefined).map(s =>
            h('li', null, h('button', { type: 'button', class: 'ci-link', onclick: () => { video.currentTime = s.startMs / 1000; video.play().catch(() => {}); } }, time(s.startMs) + ' ' + s.chapter))));
          $('ci-close').textContent = w('close');
          if (typeof dialog.showModal === 'function') { if (!dialog.open) dialog.showModal(); } else dialog.setAttribute('open', '');
        }

        function stop() {
          const video = $('ci-video');
          video.pause();
          video.removeAttribute('src');
          video.load();
        }

        $('ci-close').addEventListener('click', () => { const d = $('ci-player'); if (typeof d.close === 'function') d.close(); else { d.removeAttribute('open'); stop(); } });
        $('ci-player').addEventListener('close', stop);
        $('ci-q').addEventListener('input', e => { query = e.target.value; render(); });
        render();
        })();

        """;
}
