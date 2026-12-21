// What the film is about: the story's description, one text for every language or one per language,
// carried in steps.json for the cut — the TypeScript side of the .NET SDK's [CuelineStory(Description)]
// and [CuelineDescription], tested against the built package (npm run build first).
'use strict';

const test = require('node:test');
const assert = require('node:assert/strict');

const { Step, Story, stepsJson } = require('../dist/index.js');

const steps = () => [Step.still().cue('en', 'One.').cue('pl', 'Jeden.')];

// Why: a story that declares no description leaves steps.json exactly as it was — the conformance cases
// hold every SDK to those bytes — and the cut takes the first paragraph of the narration instead.
test('a story without a description writes none into steps.json', () => {
  const story = new Story('A', {}, steps());

  assert.equal(story.descriptionFor('en'), undefined);
  assert.equal(JSON.parse(stepsJson(story)).descriptions, undefined);
});

// Why: one text is the description in every language the story speaks, as [CuelineStory(Description)]
// is in .NET; it is trimmed, and a blank one is no description at all.
test('one description is the description in every language', () => {
  const story = new Story('A', { description: '  How to add a customer.  ' }, steps());

  assert.equal(story.descriptionFor('pl'), 'How to add a customer.');
  assert.deepEqual(JSON.parse(stepsJson(story)).descriptions, { en: 'How to add a customer.', pl: 'How to add a customer.' });
  assert.equal(new Story('B', { description: '   ' }, steps()).descriptionFor('en'), undefined);
});

// Why: a description per language is what [CuelineDescription(lang, ...)] is in .NET; its code is read
// as every code is, and a language left out gets none, so the cut falls back to the narration there.
test('a description per language is read by its language code', () => {
  const story = new Story('A', { description: { PL: 'Jak dodać klienta.' } }, steps());

  assert.equal(story.descriptionFor('pl'), 'Jak dodać klienta.');
  assert.equal(story.descriptionFor('PL'), 'Jak dodać klienta.');
  assert.equal(story.descriptionFor('en'), undefined);
  assert.deepEqual(JSON.parse(stepsJson(story)).descriptions, { pl: 'Jak dodać klienta.' });
});

// Why: a code that is not a language, an empty text, and one language given twice are mistakes said when
// the story is read, as in .NET, rather than a film published with the wrong text or none.
test('a wrong description stops the story when it is read', () => {
  assert.throws(() => new Story('A', { description: { english: 'One.' } }, steps()), /'english', which is not a language code/);
  assert.throws(() => new Story('A', { description: { en: ' ' } }, steps()), /in 'en' is empty/);
  assert.throws(
    () => new Story('A', { description: { pl: 'Jak dodać klienta.', PL: 'Dodawanie klienta.' } }, steps()),
    /'pl' twice: "Jak dodać klienta." and "Dodawanie klienta."/,
  );
  assert.throws(() => new Story('A', { description: ['One.'] }, steps()), TypeError);
});

// Why: steps.json is compared byte for byte across SDKs; the same story with the same descriptions in
// .NET (StoryDescriptionTests) writes the same "descriptions", after every other key, in the order of the
// story's languages.
test('steps.json carries the descriptions as the .NET SDK writes them', () => {
  const story = new Story('HowToAddACustomer', { description: { PL: ' Jak dodać klienta. ', en: 'How to add a customer.' } }, steps());

  assert.ok(
    stepsJson(story).trimEnd().endsWith(
      ['  ],', '  "descriptions": {', '    "en": "How to add a customer.",', '    "pl": "Jak dodać klienta."', '  }', '}'].join('\n'),
    ),
  );
});
