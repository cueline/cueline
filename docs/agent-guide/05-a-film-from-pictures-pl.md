# 05 – Film ze zdjęć

„Zrób z tych dwóch zdjęć reklamę 9:16”. To film Cueline, w którym nie ma aplikacji: każdy krok jest
klipem, czyli sceną HTML filmowaną przez Cueline klatka po klatce. Zdjęcia, powolne przybliżenie,
podpisy, narrację, muzykę i planszę końcową składa `cueline render` — bez własnych poleceń ffmpeg i
bez programu do montażu. Zobacz [zasady dla agentów](README.md#rules-that-hold-everywhere): nigdy nie zapisuj w
`.cueline/cache` i nigdy nie udawaj osi czasu.

## 1. Projekt

W istniejącym projekcie Cueline dodaj historię. W innym razie utwórz projekt:

```
cueline init promo --yes --languages pl
cd promo
cueline doctor
```

W `cueline.json` ustaw pionowy obraz i wskaż muzykę:

```jsonc
{
  "languages": ["pl"],
  "capture": { "width": 1080, "height": 1920 },
  "look": { "music": { "file": "theme.mp3", "volume": 0.25, "duckTo": 0.06 } }
}
```

Zostaw `"voices"` zapisane przez `init` i przekaż osobie ostrzeżenie o głosie, jeśli `init` je wypisał
([sprawdź przed publikacją](../narration.md#voices)). `"capture"` sprawia, że sam film ma 1080×1920; nie ustawiaj
`"encoding.formats"` — wersja `vertical` powstaje z filmu poziomego i mieści klipy w całości
na rozmytym tle, a tu chodzi o coś innego.
Cueline nie zawiera muzyki: poproś człowieka o utwór, który ma prawo opublikować, albo pomiń
`look.music`.

## 2. Pliki

Wszystko w `.cueline/assets`: zdjęcia, muzyka i jedna strona HTML na scenę.

`photo1.html` — zdjęcie z powolnym przybliżeniem i podpisem:

```html
<!doctype html>
<meta charset="utf-8">
<style>
  html, body { margin: 0; width: 1080px; height: 1920px; overflow: hidden; background: #000; }
  img { width: 1080px; height: 1920px; object-fit: cover; animation: zoom 7s ease-in-out both; }
  p { position: absolute; left: 80px; right: 80px; bottom: 420px; margin: 0; padding: 32px;
      font: 600 64px/1.25 "Segoe UI", sans-serif; text-align: center; color: #fff;
      background: rgba(0, 0, 0, .65); border-radius: 24px; animation: in 600ms 300ms ease-out both; }
  @keyframes zoom { from { transform: scale(1); } to { transform: scale(1.12); } }
  @keyframes in   { from { opacity: 0; } to { opacity: 1; } }
</style>
<img src="photo1.jpg" alt="">
<p>Ogród, który sam się podlewa</p>
```

`contact.html` — plansza końcowa z kontaktem:

```html
<!doctype html>
<meta charset="utf-8">
<style>
  body { margin: 0; width: 1080px; height: 1920px; display: flex; flex-direction: column;
         align-items: center; justify-content: center; gap: 48px; background: #14161b; color: #f4f5f7;
         font: 56px/1.3 "Segoe UI", sans-serif; text-align: center; }
  h1 { margin: 0; font-size: 96px; }
  body > * { animation: in 600ms ease-out both; }
  @keyframes in { from { opacity: 0; } to { opacity: 1; } }
</style>
<h1>Przykładowe Ogrody</h1>
<div>example.com</div>
<div>kontakt@example.com</div>
```

Wpisuj tylko dane kontaktowe podane przez człowieka. Ruch robimy według
[02 – Scenes and animations](02-scenes-and-animations.md). Długość animacji odpowiada `length` kroku;
gdy zdanie trwa dłużej, klip zatrzymuje się na ostatniej klatce, dlatego dobierz obie długości do
zdania.

## 3. Historia

Zastąp kroki ze szkieletu (atrybuty i `using` swojego frameworka testowego zostaw):

```csharp
[CuelineStory(Slug = "promo", Title = "Przykładowe Ogrody", Description = "Ogród, który sam się podlewa.")]
public sealed class Promo : PlaywrightStoryTest
{
    protected override IEnumerable<Step> Story() =>
    [
        Step.Clip("photo1.html", length: TimeSpan.FromSeconds(7))
            .Cue("pl", "Wyobraź sobie ogród, który sam się podlewa."),

        Step.Clip("photo2.html", length: TimeSpan.FromSeconds(7))
            .Cue("pl", "Projektujemy go, budujemy i o niego dbamy."),

        Step.Clip("contact.html", length: TimeSpan.FromSeconds(4))
            .Cue("pl", "Napisz do nas."),
    ];
}
```

Przy kilku językach dopisz je do `"languages"`, dodaj `.Cue` w każdym, a w kroku nazwij stronę
`photo1-{lang}.html` i przygotuj plik na język (`photo1-en.html`, `photo1-pl.html`). W TypeScripcie
krok to `Step.clip('photo1.html', 7)`.

## 4. Render

Najpierw sprawdź układ strony:

```
cueline shoot .cueline/assets/photo1.html check.png --width 1080 --height 1920
```

Potem zbuduj i wyrenderuj:

```
dotnet build
cueline render bin/Debug/net10.0/Promo.dll promo --strict
```

Nazwa biblioteki pochodzi od nazwy pliku projektu. Film to `artifacts/films/promo/pl/promo-pl.mp4`.
Podpisy są częścią stron; napisy z narracji leżą obok filmu jako `.vtt` i `.srt`, nie są wypalone w
obrazie. Przeczytaj wynik do końca ([03 – Render and checks](03-render-and-checks.md)). Gdy render nie może się
odbyć, uruchom `cueline doctor`, powiedz osobie, co wypisał, i zapytaj, co dalej.
