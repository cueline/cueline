# The reference site

**Atlas of Elsewhere** — a small atlas of places that do not exist, in English (`en/`) and Polish
(`pl/`). Cueline's own stories, conformance cases and browser tests play on it, so it never changes
under a frozen case and needs no network: plain HTML and CSS, system fonts, hand-drawn SVG, and one
short script for the search. Every word and drawing was made for these tests.

| Page | What it is there to show |
|---|---|
| `index.html` | header with the brand, search box, sections, language switch and the signed-in reader's e-mail; a hero picture; cards; a footer |
| `search.html` | search results for `?q=` (`assets/search.js` keeps the entries whose words contain every word typed), an empty state |
| `lumenport.html` | a long entry: contents with anchors (`#toc-<section>` → `#<section>`), a lead, a figure with a caption that opens full size (`#picture`, CSS `:target`), a facts table, a data table, a quote, six sections to scroll through |
| `ashby-vale.html` | a second, shorter entry — what the second take of a story opens |
| `contribute.html` | a form (text, select, textarea, checkbox, button; sending shows `#sent`) and three things a film must cover: an e-mail, an account number and a token |

Every page exists in both languages under the same name, and the language switch (`#languages`) links
one to the other. The ids stories reach for — `q`, `account`, `languages`, `title`, `figure`, `picture`,
`contents` — are the same in both, and section ids are in the page's own language (`Harbour`, `Port`).

## How tests open it

From the files, never from a server: a test project copies the folder beside its build output
(`<None Include="..\..\site\**\*" LinkBase="site" CopyToOutputDirectory="PreserveNewest" />`) and opens
`file:///…/site/<language>/<page>` — see `AtlasPage.Address` in `test/fixtures/atlas`. The search reads
its query from the address, so it works from a file too.

## What is checked

`test/unit/Site/ReferenceSiteTests.cs`: every link and anchor inside the site reaches something that is
there; nothing names an address outside it (the SVG namespace aside); every page is well-formed HTML with
a language, a character set and a title, unique ids, text alternatives and labels that name a field; and
every page is there in both languages with the ids the stories use.

Changing a page changes the pictures every case was frozen from: render and freeze the cases again
(`test/conformance/README.md`).
