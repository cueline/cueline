# Narration: voices and pronunciation

## Voices

Each language is read by one voice of one engine, set in `"voices"` in `cueline.json`. Five engines
are built in and are chosen by name — no script, no `engines` entry, nothing in the file but the
engine and the voice:

| Engine | `"engine"` | Cost — as of 2026-11-07, check before you rely on it | Needs |
|---|---|---|---|
| Piper | `piper` | **Free**, open source, runs on your machine, no account, no network once the voice is downloaded | `cueline install piper` (or `pipx install piper-tts` and a voice on disk) |
| Azure AI Speech | `azure` | Free tier (F0): **0.5 million characters a month** of neural voices, 20 requests a minute. Paid (S0): $15 per million characters for neural voices ([pricing][azure-price], [limits][azure-limits]) | a key and its region |
| ElevenLabs | `elevenlabs` | Free plan: **10,000 credits a month**, non-commercial use only, with attribution; library voices cannot be used over the API on the free plan. Starter: $6 a month, 30,000 credits ([pricing][eleven-price], [terms][eleven-billing], [voices][eleven-voices]) | an API key |
| Google Cloud Text-to-Speech | `google` | Free every month: **4 million characters** of Standard and WaveNet voices, **1 million** each of Neural2, Chirp 3 HD and Studio. Then $4 (Standard, WaveNet), $16 (Neural2), $30 (Chirp 3 HD), $160 (Studio) per million. A billing account is required even for the free part ([pricing][google-price]) | an API key, or a service account |
| OpenAI | `openai` | Paid, per use ([pricing][openai-price]) | an API key |

A sentence is paid for once: every clip is cached by its words, engine, voice, language and settings,
so a second render — on any machine sharing the cache — costs nothing. A film of 18 sentences is about
500 characters per language. ElevenLabs says its default voices stop working after 31 December 2026
([voices][eleven-voices]): choose one from your own "My Voices".

### Hear a voice before making a film

```
cueline voices --lang pl                    # the voices the engine of "pl" has; * marks the one in use
cueline voices --engine azure --lang pl     # the voices of another engine
cueline voices --sample pl                  # say one sentence in the "pl" voice; prints where the file is
cueline voices --sample pl --engine azure --voice pl-PL-MarekNeural   # a voice not in cueline.json yet
cueline voices --sample pl --rate -8% --play                          # slower, and open it in the player
```

`cueline speak --sample pl` does the same. A sample is said once and kept in `.cueline/cache/samples`.
`cueline doctor` says whether the key each voice needs is there, without sending anything; a missing
key is a warning, not a failure, since a film whose clips are all cached needs none.

### What goes in `cueline.json`

```jsonc
{
  "languages": ["en", "pl"],
  "voices": {
    // Piper: the voice is the model's name. Free, offline.
    "en": { "engine": "piper", "voice": "en_US-ljspeech-high" },

    // Azure: the voice's ShortName. "rate" and "style" are optional.
    "pl": { "engine": "azure", "voice": "pl-PL-AgnieszkaNeural", "rate": "-8%" }

    // ElevenLabs: a voice id, or the name of a voice in "My Voices". "model" is optional.
    // "pl": { "engine": "elevenlabs", "voice": "Rachel", "model": "eleven_multilingual_v2" }

    // Google: the voice's name; its language is read from the name.
    // "pl": { "engine": "google", "voice": "pl-PL-Wavenet-A", "rate": "0.95" }
  }
}
```

Every string means one thing:

| Key | Means | Engines |
|---|---|---|
| `engine` | `piper`, `azure`, `elevenlabs`, `google`, `openai` — or an engine of your own in `"engines"` | all |
| `voice` | the voice, exactly as `cueline voices` lists it | all |
| `rate` | how fast: `"-8%"`, `"+10%"`, or a multiplier such as `"0.92"`. Azure takes 50–200%, Google and OpenAI 25–400%, ElevenLabs 70–120% | azure, elevenlabs, google, openai |
| `style` | a speaking style the voice has, such as `"cheerful"` — `cueline voices` lists each voice's styles; for OpenAI, words the model is told, such as `"warm and calm"` | azure, openai |
| `model` | which model speaks; `eleven_multilingual_v2` when left out (`eleven_flash_v2_5` is half the price); OpenAI: `gpt-4o-mini-tts` when left out | elevenlabs, openai |
| `cacheAs` | *(rarely)* what the speech cache calls this voice — only when moving from an engine of your own to a built-in one; see below | all |
| `secretsId` | *(top level, optional)* the name of one more `dotnet user-secrets` store to read keys from — only to reuse a store that already exists, such as an application's `UserSecretsId` | all |

A setting an engine does not understand is refused when the file is read, not ignored. An engine of
your own defined in `"engines"` under the name `azure` (the way Azure had to be reached before it was
built in) still wins over the built-in one.

A busy or failing service (HTTP 429, 500, 502, 503, 504, a dropped connection, a timeout) is asked
again after a growing wait — at most two minutes at a time and five minutes in all per sentence.
Google takes at most 5000 bytes of text per request; a longer paragraph is split between sentences.

### Moving from your own Azure script to the built-in engine

Projects that reached Azure through a script of their own in `"engines": { "azure": ... }` keep
working unchanged — that entry still wins. To move to the built-in engine and keep every clip
already said:

1. Remove the `"azure"` entry from `"engines"`.
2. Add to each voice what the script did to it — for a script that read everything at -8%,
   `"rate": "-8%"`.
3. Add `"cacheAs"` with the voice's name, so the clips keep the key the script gave them:

```jsonc
"pl": { "engine": "azure", "voice": "pl-PL-AgnieszkaNeural", "rate": "-8%", "cacheAs": "pl-PL-AgnieszkaNeural" }
```

4. Put the key and region where the built-in engine reads them (below); a `-SecretsId <guid>` the
   script took becomes `"secretsId": "<guid>"`.

Without step 3, the rate becomes part of every clip's key and the whole narration is said — and paid
for — once more. `cacheAs` only works if the old engine was also called `azure` and produced the same
format (MP3); it says "this sounds like the old clips", so set it only when it does. Changing the voice or
the rate later while keeping `cacheAs` would serve the old clips for the new setting — remove
`cacheAs` when you change either.

### Keys: where to put what

Keys never go in `cueline.json`, which is committed. Each key has **one name**, used both as an
environment variable and as an entry in `dotnet user-secrets`:

| Engine | Name | Value |
|---|---|---|
| azure | `CUELINE_AZURE_SPEECH_KEY` | KEY 1 from the resource's **Keys and Endpoint** page |
| azure | `CUELINE_AZURE_SPEECH_REGION` | the **Location/Region** on the same page, as one word: `westeurope`, `eastus` |
| elevenlabs | `CUELINE_ELEVENLABS_API_KEY` | the API key (`ELEVENLABS_API_KEY` is read too) |
| google | `CUELINE_GOOGLE_TTS_API_KEY` | an API key allowed to call the Cloud Text-to-Speech API |
| google | `GOOGLE_APPLICATION_CREDENTIALS` | instead of a key: the path of a service account's JSON key file |
| openai | `CUELINE_OPENAI_API_KEY` | a secret key from platform.openai.com, **API keys** (`OPENAI_API_KEY` is read too) |

Put each one in **either** place:

```
# Once per machine, for every project — stored outside the repository, in your user profile:
dotnet user-secrets set CUELINE_AZURE_SPEECH_KEY <key> --id cueline
dotnet user-secrets set CUELINE_AZURE_SPEECH_REGION westeurope --id cueline

# Or as environment variables — what a CI pipeline does, from its secret store:
setx CUELINE_AZURE_SPEECH_KEY <key>        # Windows, takes effect in new terminals
export CUELINE_AZURE_SPEECH_KEY=<key>      # bash/zsh, add it to your profile
```

`--id cueline` names the store Cueline always reads; nothing else is needed, and it works without a
.NET project. `dotnet user-secrets list --id cueline` shows what is kept there.

**Order.** Cueline looks in the store `"secretsId"` names (if any), then in the store `cueline`, then
in the environment — stores first, because a store is chosen on purpose while an environment variable
is often left over from another project; a CI machine has no stores, so there the environment is all
there is. **Azure's key and region come from the same place**: if the first place with a key has no
region, Cueline stops and says which place is short of it, rather than pairing a key from one place
with a region from another.

**The region is a short word** with at most one digit at the end (`westeurope`, `eastus2`). Anything
else — most often KEY 1 pasted into the region by mistake — is refused without being shown. The store is a plain file in your profile
(`%APPDATA%\Microsoft\UserSecrets\cueline\secrets.json`, `~/.microsoft/usersecrets/cueline/` elsewhere),
not encrypted — it keeps keys out of the repository, which is what it is for. Keys are never printed, in
any message.

### Getting a key

- **Piper** — no key. `cueline install piper` downloads the program and the voices `cueline.json`
  names, checked by SHA-256 (see [What the installers do](getting-started.md#what-the-installers-do)); `cueline install piper --voice
  pl_PL-gosia-medium` one more voice. A voice named like that is read from the installed voices, and a
  `<voice>.onnx` in the folder `cueline.json` is in still wins — so a Piper installed with
  `pipx install piper-tts` ([OHF-Voice/piper1-gpl](https://github.com/OHF-Voice/piper1-gpl), GPL-3.0)
  and a voice fetched with `python -m piper.download_voices` keep working as before.
  `cueline install piper --list pl` (or `cueline voices --engine piper --lang pl`) lists every voice.
- **Azure** — in the [Azure portal](https://portal.azure.com) create a **Speech** resource (or an
  Azure AI Foundry / AI services resource), pick a region and the **Free F0** tier if offered, then open
  **Resource Management → Keys and Endpoint**: copy KEY 1 and the Location.
- **ElevenLabs** — sign up at [elevenlabs.io](https://elevenlabs.io), then
  [Settings → API keys](https://elevenlabs.io/app/settings/api-keys) → create a key (you can limit it
  to Text to Speech and give it a credit quota). Add the voice you want to **My Voices** and use its
  name or id.
- **Google** — in the [Google Cloud console](https://console.cloud.google.com) create or choose a
  project, link a billing account, enable the **Cloud Text-to-Speech API**, then **APIs & Services →
  Credentials → Create credentials → API key**, and restrict the key to that API. Where API keys are
  not allowed, create a service account instead and point `GOOGLE_APPLICATION_CREDENTIALS` at its
  JSON key file. Google's own pages describe service accounts for this API; the service accepts an API
  key too, though Google's documentation does not say so.

[azure-price]: https://azure.microsoft.com/en-us/pricing/details/cognitive-services/speech-services/
[azure-limits]: https://learn.microsoft.com/en-us/azure/ai-services/speech-service/speech-services-quotas-and-limits
[eleven-price]: https://elevenlabs.io/pricing
[eleven-billing]: https://elevenlabs.io/docs/overview/administration/billing
[eleven-voices]: https://elevenlabs.io/docs/overview/capabilities/voices
[google-price]: https://cloud.google.com/text-to-speech/pricing
[openai-price]: https://platform.openai.com/docs/pricing

Anything else that reads text and writes a file can be an engine of your own: a `command`, its
`args` with `{voice}` and `{out}`, and the `extension` it writes, in `"engines"`. The text arrives on
standard input.

## Pronunciation

A narrator reads what it is given. "Zorbic" comes out English in a Polish film, "MEPS" is spelled
M-E-P-S, and "MEPS-A" becomes "mepsa". Three layers fix that, and a story is written the same way
whatever engine reads it:

| Layer | Where | What it does |
|---|---|---|
| Tokens | `[[app]]` in a cue, `"pronounce"` in `cueline.json` | the story marks a word; each language says how it sounds |
| Lexicon | `"lexicon"` in `cueline.json` | words found in every cue with no marking, inflected forms included |
| Engine | built in | each word said the engine's own way when it has one, replaced text otherwise |

```jsonc
"lexicon": {
  "pl": {
    "Zorbic": "Zorbik",                                // what to say
    "MEPS":    "Meps",
    "MEPS-A":  { "say": "Meps A", "ipa": "ˈmɛps ˈa" },  // text, and phonemes for engines that take them
    "NIP":     { "spell": true },                       // letter by letter
    "Page Object": { "lang": "en-US" }                  // in English, inside a Polish sentence
  }
}
```

**One dictionary for many projects.** `"lexiconFiles": ["~/.cueline/lexicon.json", "../shared/lexicon.json"]`
lists files with the same shape as `"lexicon"` (`{ "pl": { "Zorbic": "Zorbik" }, "en": { ... } }`; a top-level key
starting with `$`, like `"$schema"`, is ignored). `~/` is the user's profile folder, environment variables
are expanded, and a relative path starts at the folder of `cueline.json`. A later file overrides an earlier
one per language and word, and the project's own `"lexicon"` overrides them all — whatever case the word is
written in (`zorbic` in `cueline.json` replaces `Zorbic` from a shared file), except that an entry with `"spell"`
or `"matchCase"` on either side replaces and is replaced only by the same letters in the same case. A missing or invalid file
stops the run with its path as written and in full. `cueline lexicon show "<sentence>"` lists each entry the
sentence uses with the file it came from (`cueline.json` for the project's own), so a word said wrongly is
fixed where it is written.

How a word is found: the longest entry wins (`MEPS-A` before `MEPS`); an ending in small letters, with
a hyphen or without, is kept (`Zorbicu` is said *Zorbiku*, `MEPS-ie` *Mepsie*); a capital or a digit
after a hyphen is another name, read as written, with a warning; an entry must start a word (`XMEPS`
is not touched). Case does not matter, the same in every language and culture: `MEPS` is found as
`meps` and `Meps` too, and a word written in capitals takes an ending in capitals (`MEPSY` is `MEPS`
with *y*). Of two entries that differ only in case, the one written exactly as the text wins. A spelled
entry is found only as written, so `NIP` never spells "nip"; `"matchCase": true` does the same for any
entry (`"Grux": { "say": "Gruks", "matchCase": true }` leaves `grux` alone). `cueline lexicon pls` and the
ElevenLabs dictionary match case the same way. `forms` lists endings the rule gets wrong:
`{ "say": "Meps", "forms": { "MEPS-ie": "Mepsiu" } }`; a form that needs phonemes is written
`{ "say": "...", "ipa": "..." }` ([forms with their own ipa](pronunciation.md#forms-with-their-own-ipa)). Subtitles, the guide and the titles always show
what the story wrote — fix a word in the lexicon, never by misspelling the cue.

**Watch the ending rule with short entries.** Small letters after an entry count as an ending, so a
short entry also catches longer words that merely start with it: `"Vex"` turns `Vexora` into *(what Vex
says)* + `ora`. Give the longer word its own entry (the longest wins) or list the form under `forms`,
and check with `cueline lexicon show`.

**Good practice.** Write what the narrator should hear in its own language's spelling (`"Vexo": "Wekso"`
for a Polish voice). `spell: true` for acronyms read letter by letter (`NIP`, `PDF`), a `say` for those
read as a word. IPA for the hard cases on Azure and Google, with a `say` beside it for the other
engines: [Pronunciation](pronunciation.md) says which field to use, lists the Polish sounds in IPA and
works through an example. `lang` only with a voice that can switch (the table below); elsewhere it is ignored with a
warning, so use a respelling. Keep shared words in a `lexiconFiles` file and only the project's own in
`"lexicon"`.

The sentence "Otwórz okno MEPS-A w Zorbicu, a potem wpisz NIP." is sent:

| Engine | As |
|---|---|
| Azure, Google | SSML: `<phoneme alphabet="ipa" ph="ˈmɛps ˈa">MEPS-A</phoneme>`, `<sub alias="Zorbiku">Zorbicu</sub>`, `<say-as interpret-as="characters">NIP</say-as>` |
| ElevenLabs | `Otwórz okno Meps A w Zorbiku, a potem wpisz N-I-P.` (a phoneme tag for MEPS-A with `eleven_flash_v2`) |
| Piper, engines of your own | `Otwórz okno Meps A w Zorbiku, a potem wpisz N-I-P.` |

What each engine does natively, from its documentation:

| | Azure | Google | ElevenLabs | Piper |
|---|---|---|---|---|
| `say` | `<sub>` | `<sub>` | replaced text | replaced text |
| `ipa` | `<phoneme>` | `<phoneme>` | `eleven_flash_v2` only, single words | `say` instead |
| `spell` | `<say-as characters>` | `<say-as characters>` | `N-I-P` | `N-I-P` |
| `lang` | multilingual voices only | not Chirp 3 HD | — | — |
| `[[date:…]]`, `[[number:…]]` | `<say-as>` | `<say-as>` | as written | as written |
| `[[pause:300]]` | `<break>` | `<break>` | `<break>` (not v3, v4) | left out |
| `[[em:…]]` | three en-US voices | not Chirp 3 HD | — | — |

A multilingual Azure voice is one whose name has `Multilingual`, or a `:Dragon…` voice such as
`pl-PL-Agnieszka:DragonLatestNeural`; `[[lang:en-US|pull request]]` inside a cue has the same limits as
`lang` in the lexicon.

Where an engine cannot do what was asked and `say` cannot stand in, the word is read as written and
the render says so (`pronounce  ...` under the narration line). A voice that refuses an element
its service documents (HTTP 400 to `<phoneme>`, `<lang>` or `<emphasis>`, which not every voice or
locale takes) does not stop the render: the paragraph is said once more with those words as text, kept
in the cache under the key of that text, and the report names the voice and the element.

**Inside a cue**, the same double brackets with a colon ask the narrator for more: `[[pause:300]]`
(or `1.5s`), `[[em:zapisz]]`, `[[spell:PDF]]`, `[[lang:en-US|Page Object]]`, `[[date:12.11.2026]]`
(`[[date:mdy|11/12/2026]]`), `[[time:14:30]]`, `[[number:1200]]`, `[[ordinal:3]]`, `[[digits:4711]]`,
`[[telephone:+48 600 100 200]]`, `[[version:0.2.0]]`. `[[voice:client]]` reads the paragraph in a
voice from `"cast"` (a role, then a voice per language, like `"voices"`), and `[[style:cheerful]]` in
another Azure style. The viewer reads the words inside, never a bracket.

A language, in `[[lang:…]]` and in a lexicon entry's `"lang"`, is a BCP 47 code written in any case,
with `-` or `_` between subtags; Cueline uses its canonical form (`en_us` is `en-US`, `zh-hant-tw` is
`zh-Hant-TW`). So does every other language Cueline reads: `"languages"` and every key that is a language in
`cueline.json`, a story's `Cue`, `Chapter` and `[CuelineTitle]`, `--lang` and `--languages` on the command
line, and the MCP tools; `cueline init` writes the canonical form. A film already on disk under another case
(`-pt-br`) is still found as the film of `pt-BR`.

**What a change costs.** The cache keys what is said — the text after the lexicon, whitespace
flattened, with the engine, the voice and the language — not how it is sent: a word sent as `<sub>` and
as replaced text is the same clip. Changing an entry re-says only the sentences that use it (paid again
for a cloud voice); changing the voice or the engine re-says the whole language. Settle the lexicon
with `cueline lexicon show` and `cueline voices --sample` before rendering a series. Over MCP the check
is the `lexicon_check` tool.

```
cueline lexicon show "Otwórz okno MEPS-A w Zorbicu"       # what the narrator is sent, and the cache key
cueline lexicon show "..." --lang pl --engine piper --voice pl_PL-gosia-medium
cueline lexicon check bin/Debug/net10.0/MyTutorials.dll     # words that will likely sound wrong
cueline lexicon check [slug]                                # ... in a project played through "test.command"
cueline voices --sample pl --text "Otwórz okno MEPS-A"      # hear it
cueline lexicon pls --lang pl --out lexicon-pl.pls          # a PLS file for a service's own tools
```

**ElevenLabs also keeps the lexicon on the account.** Cueline makes a pronunciation dictionary
`cueline-<project>-<language>` from the lexicon (an alias for each `say`, letters for `spell`; phoneme
rules only in a `-phonemes` dictionary for `eleven_flash_v2`) and attaches it to every request. Cueline
still replaces the words in the text, because a dictionary cannot inflect. A new version is made only
when the lexicon changes; what was sent is remembered in `.cueline/cache/elevenlabs-dictionaries.json`,
and with nothing remembered the dictionary is found by name rather than made again. The key needs
access to pronunciation dictionaries; turn it off with `"elevenlabs": { "dictionary": false }`. It does
not change cache keys. One case where it changes the sound: a word the lexicon deliberately leaves
alone, such as `MEPS-B` next to an entry for `MEPS`, may still be replaced by the dictionary's rule
for `MEPS`. The render already warns about such words; give them an entry of their own.

### When each word is said

Two things need to know when the narrator says each word: an element lit on a word, and subtitles
that follow the narrator word by word. `"wordTimings": true` asks the engine and keeps the answer
beside the clip in the cache — keyed exactly like the audio, so an unchanged sentence is never said
again — and in `voice.json`:

| Engine | How it tells | |
|---|---|---|
| Azure | the [batch synthesis API](https://learn.microsoft.com/azure/ai-services/speech-service/batch-synthesis) with `wordBoundaryEnabled`; the same SSML, voice and MP3 | real; seconds to a couple of minutes a paragraph in Azure's queue instead of the quick call. A resource that cannot make batch jobs (401, 403, 404 to the job) says it the quick way, estimated |
| Google | a `<mark>` before every word, `v1beta1` with `enableTimePointing` | real; estimated for a paragraph whose marked SSML is over 5000 bytes (about 20 bytes a word more than the text) and for a voice that refuses the marks (asked again the ordinary way) |
| ElevenLabs | `/with-timestamps`: each character timed, joined into words | real |
| Piper, engines of your own | — | estimated |

Without `wordTimings`, or where an engine cannot tell, or for a clip made before timings were asked
for, the times are **estimated** from the clip's length and the words in it (syllables, and a breath
after a comma or a full stop) and written with `"wordsEstimated": true`. Nothing is said again to get
real ones. The narrator's words and the viewer's differ (`Zorbiku` said, `Zorbicu` written; a date said
in four words) — the words that read the same in both keep their times and the others share the time
between them.

**Light an element on a word.** Mark the word in the cue with `[[at:name|words]]` and say on the step
what happens then:

```csharp
Step.Still()
    .Cue("en", "Your changes stay when you press [[at:save|Save]], and are gone with [[at:cancel|Cancel]].")
    .Cue("pl", "Zmiany zostają po [[at:save|Zapisz]], a znikają po [[at:cancel|Anuluj]].")
    .At("save", () => Camera.LightAsync(Editor.SaveButton))
    .At("cancel", () => Camera.LightAsync(Editor.CancelButton)),

// one word in the step needs no name
Step.Do(() => Editor.SaveAsync())
    .Cue("en", "Press [[at:Save]] to keep it.")
    .At(() => Camera.LightAsync(Editor.SaveButton)),
```

The bracket is read and shown as its words, like `[[lang:…|…]]`: the name before the bar, the words
after it. Subtitles and the guide show "Save", the narrator says "Save", and the clip keeps its cache
key. `ICamera.LightAsync` brings the element into view, writes its box down for the step (close-ups and
the vertical version follow it) and lights it with `look.highlight` — no cursor, no click — the same on
a page (`camera.LightAsync(locator)`, `LightAsync(locator)` in a `PlaywrightPageObject`), a Windows desktop
(`camera.LightAsync(element)`, `LightAsync(element)` in a `DesktopObject`) and Selenium
(`camera.LightAsync(By)`). The action runs beside the step's own; the camera takes one shot at a time,
so a light never scrolls the page between a click's aim and its landing — but keep it to lighting or
pointing. A mark cannot sit inside another bracket (`[[em:[[at:…]]]]`) — a pronunciation token inside
it can (`[[at:brand|[[app]]]]`) — and a lexicon entry is looked for on each side of it, not across it.

- **When.** The moment is the first word inside the bracket, from the start of the step — the
  paragraphs and breaths before it included — and is written into `voice.json` as `steps[].marks`.
- **Several languages.** Every language that narrates the step marks every name; reading the story
  stops otherwise, as it does for a mark with no `.At` and a name marked twice. A film recorded once for
  every language lights on the first language's word; a story filmed per language
  (`[CuelineStory(PerLanguage = true)]`) lights on each language's own.
- **Without narration** — a plain test run, the measuring run, `--frames-only` — every word's action
  runs once, in the order the first language says the words, before the step's own — which is also
  where a word falls in the film, since an action ends together with its sentence. A missing element
  fails the test long before a film.

**Word-by-word subtitles:** `"subtitles": { "wordByWord": true }`. The `.vtt` file gets a WebVTT
timestamp before each word (`Click <00:00:01.350>Save`) and a `STYLE` block asking players that read it
to grey the words not yet said (`::cue(:future)`) — valid WebVTT; a player that does not support it
shows the line as before. The subtitles burned into the vertical and square versions fill in word by
word (ASS `\kf`), each piece up from its first word to its last. The `.srt` file has no way to say it
and stays as it was.
