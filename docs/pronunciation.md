# Pronunciation: `say`, `ipa` and `spell`

A lexicon entry tells the narrator how to say a word the story writes. This page is the practical
side of [the lexicon](narration.md#pronunciation): which field to use, how to write phonemes in IPA
(the International Phonetic Alphabet, the one with the "strange letters"), and how to hear the result
before a film is made.

## Which field

| The word | Field | Example |
|---|---|---|
| reads wrongly, and a respelling in the language's own letters fixes it | `say` | `"Zorbic": "Zorbik"`, `"Vexo": "Wekso"` |
| a respelling is not enough (stress, a sound the spelling cannot show) | `ipa`, **with** a `say` beside it | `"MEPS-A": { "say": "Meps A", "ipa": "ˈmɛps ˈa" }` |
| an abbreviation read letter by letter | `spell` | `"NIP": { "spell": true }` |
| a few words in another language, with a voice that can switch | `lang` | `"Page Object": { "lang": "en-US" }` |
| a word of the narrator's own language read as if it were English | `lang` of the narrator's language, with `ipa` | `"trefon": { "lang": "pl", "ipa": "ˈtrɛfɔn" }` |

Start with `say`: every engine reads it. Add `ipa` only when `say` still sounds wrong on an engine
that takes phonemes, and always keep the `say`, because:

- only Azure, Google and ElevenLabs with `eleven_flash_v2` read IPA (the table below); every other
  engine gets the `say`;
- IPA is sent only for the word as the entry writes it. An inflected form (`trefonów`, `MEPS-ie`) has
  no phonemes of the headword's, so every engine gets the `say` with the ending after it; a form that
  needs its own phonemes lists them in `forms` (`{ "say": "...", "ipa": "..." }`, see
  [below](#forms-with-their-own-ipa));
- an entry or form with `ipa` and no `say` is read as written wherever IPA is not used, and the render warns.

## Which engine reads `ipa`

Checked in the engines' code (`CapabilitiesFor`), from each service's documentation:

| Engine | `ipa` | Otherwise |
|---|---|---|
| Azure | `<phoneme alphabet="ipa">`, every voice | — |
| Google | `<phoneme alphabet="ipa">`, every voice | — |
| ElevenLabs | a phoneme tag only with the model `eleven_flash_v2`, one word at a time (not a phrase) | `say` |
| OpenAI | no | `say` |
| Piper, engines of your own | no | `say` |

A voice that refuses `<phoneme>` (HTTP 400; not every voice or locale takes it) does not stop the
render: the paragraph is said again with the `say` as text, and the report names the voice.

## Polish sounds in IPA

Write what is heard, not the letters: a final voiced consonant (`b`, `d`, `g`, `w`, `ż`) sounds
voiceless, and `n` before `k` or `g` is `ŋ`.

| Letters | IPA | How it sounds |
|---|---|---|
| a | `a` | open, central vowel |
| e | `ɛ` | open-mid front vowel |
| o | `ɔ` | open-mid back, rounded vowel |
| u, ó | `u` | close back, rounded vowel |
| i | `i` | close front vowel |
| y | `ɨ` | close central vowel, between `i` and `u` |
| ą | `ɔ̃` | nasal `ɔ` |
| ę | `ɛ̃` | nasal `ɛ` |
| sz | `ʂ` | hushing `sh`, tongue curled back |
| ż, rz | `ʐ` | voiced `ʂ`, as the `s` in "vision" with the tongue curled back |
| cz | `t͡ʂ` | `t` released into `ʂ` |
| dż | `d͡ʐ` | `d` released into `ʐ` |
| ś, si | `ɕ` | soft hush, tongue flat against the palate |
| ź, zi | `ʑ` | voiced `ɕ` |
| ć, ci | `t͡ɕ` | `t` released into `ɕ` |
| dź, dzi | `d͡ʑ` | `d` released into `ʑ` |
| c | `t͡s` | `t` released into `s` |
| dz | `d͡z` | `d` released into `z` |
| ń, ni | `ɲ` | soft `n`, tongue flat against the palate |
| ł | `w` | semivowel, lips rounded |
| w | `v` | voiced labiodental fricative |
| ch, h | `x` | voiceless fricative at the back of the mouth |
| j | `j` | palatal semivowel |
| r | `r` | tongue-tip trill |
| g | `ɡ` (the IPA letter, U+0261) | voiced stop at the back of the mouth |
| ki, gi | `kʲ`, `ɡʲ` | `k`, `ɡ` with the tongue raised towards the palate |

The tie bar in `t͡ʂ` joins two letters into one sound; most engines also take them without it (`tʂ`).

**Stress.** `ˈ` goes before the stressed syllable, not the stressed vowel. Polish stresses the
second syllable from the end: `ˈtrɛfɔn`, `trɛˈfɔnɨ`. `ˌ` marks a weaker, secondary stress in
a long word or a name of several parts.

## Forms with their own `ipa`

A form in `forms` is a string (what to say) or an object with `say` and `ipa`. A form with an `ipa` is
a headword of its own with that `ipa`: it is found the way a headword is (the longest wins, case does
not matter unless `matchCase` is set), and every engine treats it as it treats an entry with the same
fields.

```json
{
  "lexicon": {
    "pl": {
      "trefon": {
        "say": "trefon",
        "ipa": "ˈtrɛfɔn",
        "forms": {
          "trefonowi": { "say": "trefonowi", "ipa": "trɛfɔˈnɔvi" },
          "trefonie": "trefonie"
        }
      }
    }
  }
}
```

- Azure, Google and ElevenLabs with `eleven_flash_v2` get `<phoneme alphabet="ipa">` for `trefonowi`,
  with its `say` as the fallback; every other engine gets the `say`. `trefonie`, a string, has no
  phonemes and is said from its `say` everywhere.
- A form with an `ipa` and no `say` warns, like an entry, where phonemes are not used.
- `cueline lexicon pls` writes a form with a `say` as an alias and a form with only an `ipa` as a
  phoneme. The ElevenLabs dictionary does the same, a phoneme only where the model reads one.
- `cueline lexicon show` and the `lexicon_check` MCP tool list a form as the entry it is.

## Hearing it before a film

```
cueline lexicon show "Zużyto 5 trefonów" --lang pl                 # what the voice is sent, and the file the entry is in (free)
cueline lexicon show "Zużyto 5 trefonów" --lang pl --engine azure --voice pl-PL-AgnieszkaNeural   # ... as another engine gets it
cueline voices --sample pl --text "Zużyto 5 trefonów" --play       # hear it, through the lexicon, as a film would say it
cueline lexicon check bin/Debug/net10.0/MyTutorials.dll            # words in the stories that will likely sound wrong
```

`--sample` is paid for once on a cloud voice and kept in `.cueline/cache/samples`; the same sentence
in the same voice is not paid again. Over MCP the same checks are `lexicon_check` with `sentence`
and `voices` with `voice` and `language`.

## Example: a word of the narrator's language read as English

A made-up product word, `trefon`, stands in here for any word of this kind. Say a Polish voice reads
`trefony` as if it were English. The word is said exactly as it is written, so it needs no other
spelling: the voice has to be told the word is Polish. **When a narrator reads a word of its own
language as English, use `lang`**, and give the IPA so an engine that takes phonemes cannot guess. A
respelling in `say` does not help here: whatever letters it uses, the voice still reads them as English.

```json
{
  "lexicon": {
    "pl": {
      "trefon":    { "lang": "pl", "ipa": "ˈtrɛfɔn" },
      "trefony":   { "lang": "pl", "ipa": "trɛˈfɔnɨ" },
      "trefonów":  { "lang": "pl", "ipa": "trɛfɔˈnuf" },
      "trefonem":  { "lang": "pl", "ipa": "trɛˈfɔnɛm" },
      "trefonach": { "lang": "pl", "ipa": "trɛˈfɔnax" },
      "trefonom":  { "lang": "pl", "ipa": "trɛˈfɔnɔm" },
      "trefonami": { "lang": "pl", "ipa": "trɛfɔˈnamʲi" }
    }
  }
}
```

- IPA goes only with the word an entry writes, so each form that needs it has phonemes of its own: a
  headword of its own, as above, or a form of `trefon` (next section). The longest headword wins, so
  `trefony` is said from its own entry, not as `trefon` with an ending.
- `lang` covers the forms too: a form with no headword of its own (`trefonowi`) is `trefon` with an
  ending, still wrapped in `lang`, only without phonemes.
- Case does not matter: `Trefony` at the start of a sentence, or `TREFONY` in a heading, is found by
  `trefony`, so one headword per word is enough.
- What each engine gets:
  - Azure and Google get `<phoneme alphabet="ipa">` for every headword above, inside
    `<lang xml:lang="pl">` where the voice can switch language (Azure's multilingual voices, Google
    except Chirp). A form with no headword gets only the `<lang>`, or, where the voice cannot switch,
    nothing, and the render warns.
  - ElevenLabs (other than `eleven_flash_v2`), OpenAI and Piper take neither phonemes nor a language
    inside a sentence: they get the text as written, no entry changes how they read it, and the render
    warns for each word. With such an engine, pick a voice that reads the word well, or say the sentence
    another way.
- A word that only starts with `trefon` is caught too (`trefonizer` is `trefon` with an ending). Give
  it an entry of its own if it should sound otherwise.
- Put words like this in your [shared lexicon](narration.md#pronunciation) (`"lexiconFiles"`), so
  every project says them the same way.

Listen with `cueline voices --sample pl --text "Zużyto 5 trefonów, a każdy trefon kosztuje."`.
