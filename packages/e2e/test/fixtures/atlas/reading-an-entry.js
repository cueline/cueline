// The Atlas story of test/conformance/cases/01-reading-an-entry, written once for both runners:
// `define(story, test)` registers it with the runner's `story`. Only described here, so the page object
// is never reached; a step's action touches nothing until it runs.
'use strict';

const path = require('node:path');
const { pathToFileURL } = require('node:url');

const { InsetSource, Redaction, Step } = require('../../../dist/index.js');

const nothing = () => undefined;

/** The reference site of the repository (test/site), opened from its files. */
const site = path.join(__dirname, '..', '..', '..', '..', '..', 'test', 'site');

function steps(language) {
  const harbour = language === 'pl' ? 'Port' : 'Harbour';
  const otherLanguage = language === 'pl' ? 'English' : 'Polski';

  return [
    Step.clip('intro.html', 5)
      .chapter('en', 'Reading an entry')
      .chapter('pl', 'Jak czytać hasło')
      .cue('en', 'New to the Atlas of Elsewhere? In one minute you will find any entry, see its pictures and read it in your language.')
      .cue('pl', 'Pierwszy raz w Atlasie Gdzieindziej? W minutę nauczysz się znaleźć dowolne hasło, obejrzeć jego rysunki i przeczytać je w swoim języku.'),

    Step.agenda()
      .cue('en', 'Four short steps, and you are ready to read.')
      .cue('pl', 'Cztery krótkie kroki i możesz zacząć czytać.'),

    Step.still()
      .chapter('en', 'Find an entry')
      .chapter('pl', 'Znajdź hasło')
      .cue('en', 'Every entry starts with a question, and in the atlas the question goes here, in the search box.')
      .cue('pl', 'Każde hasło zaczyna się od pytania, a w atlasie pytanie wpisujemy właśnie tutaj, w pole wyszukiwania.')
      .inset(InsetSource.capture(() => Promise.reject(new Error('never photographed: only described'))), { position: 'bottom-right' })
      .redact(Redaction.selector('#account')),

    Step.do(nothing)
      .cue('en', 'We type Lumenport, press Enter, and the atlas lists what it found.')
      .cue('pl', 'Wpisujemy Lumenport, naciskamy Enter i atlas pokazuje, co znalazł.'),

    Step.do(nothing)
      .cue('en', 'One click on the result opens the entry.')
      .cue('pl', 'Jedno kliknięcie w wynik otwiera hasło.'),

    Step.do(nothing)
      .chapter('en', 'The entry at a glance')
      .chapter('pl', 'Hasło w skrócie')
      .closeUp()
      .hold(1500)
      .cue('en', 'The title tells you at once that this is the entry you were looking for.')
      .cue('pl', 'Tytuł od razu mówi, że to właśnie hasło, którego szukasz.'),

    Step.do(nothing)
      .hold(2000)
      .cue('en', 'Click a picture to see it full size, with its description and its author.')
      .cue('pl', 'Kliknij rysunek, a zobaczysz go w pełnym rozmiarze, razem z opisem i autorem.'),

    Step.offCamera(nothing),

    Step.do(() => harbour)
      .chapter('en', 'Go to a section')
      .chapter('pl', 'Przejdź do sekcji')
      .hold(3500)
      .cue('en', 'A long entry? The table of contents takes you straight to the part you need, here: the harbour.')
      .cue('pl', 'Długie hasło? Spis treści zaprowadzi Cię prosto do potrzebnej części, tutaj do portu.'),

    Step.do(nothing)
      .chapter('en', 'In your language')
      .chapter('pl', 'W Twoim języku')
      .cue('en', 'Prefer another language? The language switch opens the same entry in it.')
      .cue('pl', 'Wolisz inny język? Przełącznik języków otworzy to samo hasło w wybranym języku.'),

    Step.do(() => otherLanguage)
      .hold(1500)
      .cue('en', 'That is all it takes. Happy reading!')
      .cue('pl', 'To wszystko. Miłej lektury!'),
  ];
}

const options = {
  order: 1,
  perLanguage: true,
  settings: { 'look.click.size': 70 },
  url: language => pathToFileURL(path.join(site, language, 'index.html')).href,
};

/** Registers the story with Playwright Test's `story(test, ...)`. */
exports.playwright = (story, test) => story(test, 'ReadingAnEntry', options, stage => steps(stage.language));

/** Registers the story with Cypress's `story(...)`. */
exports.cypress = story => story('ReadingAnEntry', options, stage => steps(stage.language));
