# Meta declarations and the build-time checks

A story can say things about itself that Cueline does not use but whatever publishes the films does:
a category, an audience, a place in a menu.

```csharp
[CuelineStory(Order = 10, Line = "help")]
[CuelineMeta("category", "customers")]
[CuelineMeta("menuOrder", "3")]
public sealed class AddCompany : PlaywrightStoryTest { ... }
```

Left alone, any name and any value goes. Once `cueline.json` declares the names, every story is
**checked against them while the project compiles**. A misspelt category stops the build, with the line,
the name it most likely meant and the values allowed. You find out in the editor, not in the published catalogue.

## Declaring meta

```jsonc
{
  "meta": {
    "category":  { "required": true, "values": ["company", "customers", "projects"] },
    "menuOrder": { "type": "int", "default": 0 },
    "beta":      { "type": "bool" }
  }
}
```

| Field      | Meaning | Left out |
|------------|---------|----------|
| `type`     | `"string"`, `"int"` or `"bool"`. An int is a whole number (`"10"`); a bool is `"true"` or `"false"`. | `"string"` |
| `required` | Every story has to say it. A `default` says it for a story that does not, so a required name with a default is never missing. | `false` |
| `default`  | What a story that does not say it is taken to say. It is filled in when the story is read, so `steps.json`, `cueline describe` and the index see it. | nothing |
| `values`   | The values it may take, compared as its type compares them (`"07"` is `7` for an int). | any value of its type |

Once `"meta"` declares anything, a name it does not declare is an error. With no `"meta"`, or an empty one, nothing is checked.

### Per line

A line changes a declaration field by field. The fields it does not name stay as the file has them:

```jsonc
{
  "meta": { "category": { "required": true, "values": ["company", "customers"] } },
  "lines": {
    "help":      { "default": true },
    "internals": { "meta": { "category": { "required": false } } }
  }
}
```

Stories in `internals` may leave `category` out, but a value they do give must still be `company` or
`customers`. A line can add a name of its own. `"category": null` in a line removes the declaration
for that line. Each story is checked by **its own** line: the one in `[CuelineStory(Line = ...)]`, or the
line marked `"default": true` if the story names none.

## Where the checks run

- **While the project compiles**, in the editor and in `dotnet build`. The Roslyn analyzer ships inside
  the `Cueline` package, which every story project gets, whichever Cueline package it references. It
  reads the `cueline.json` in the project's folder, or the nearest one above it, which is the file the run
  finds. Without that file, it checks only `[CuelineSetting]` keys and values, because those don't depend on the file.
- **`cueline stories`** runs the same checks with the same codes and messages. It covers stories the
  analyzer doesn't see: tests in another language, which list their stories in `stories.json` (with an
  optional `"meta"` per story), and builds with the analyzer turned off. It exits with 1 if it finds a problem.
- **`cueline doctor`** checks the declarations themselves (CUE005). It has no stories to read.

To turn the analyzer off for one project, add this to the project file:

```xml
<PropertyGroup>
  <CuelineAnalyzer>false</CuelineAnalyzer>
</PropertyGroup>
```

## Diagnostics

All are errors.

<a id="cue001"></a>
### CUE001: a required meta is missing

```
Story "add-company" has no meta "category" (required in cueline.json). Add [CuelineMeta("category", "...")]. It takes: company, customers.
```

The story's line requires the name, has no default for it, and the story doesn't say it. Add the
attribute, give the declaration a `default`, or make it not required for the story's line.

<a id="cue002"></a>
### CUE002: the meta is not declared

```
Meta "categroy" of story "add-company" is not declared in cueline.json. Did you mean "category"? Declared: category, menuOrder.
```

Usually a typo. If it's a new name, declare it under `"meta"`.

<a id="cue003"></a>
### CUE003: the value is not allowed

```
Meta "category" of story "add-company" is "klienci", which is not allowed in cueline.json. Allowed: company, customers.
```

<a id="cue004"></a>
### CUE004: the value is not of the declared type

```
Meta "menuOrder" of story "add-company" is "ten", and it is an int in cueline.json: a whole number, "10".
```

<a id="cue005"></a>
### CUE005: a declaration contradicts itself

```
Meta "menuOrder" in cueline.json has "default": "first", which is not an int.
```

This covers a `type` other than `string`, `int` or `bool`, a default or a listed value that isn't of the type, and a
default that isn't among the `values`. It is reported against `cueline.json` itself, once, and also by
`cueline doctor`.

<a id="cue010"></a>
### CUE010: the setting does not exist, or a story cannot set it

```
"encodng.crf" is not a setting of cueline.json. Did you mean "encoding.crf"?
"paths.cache" is one setting for the whole project, so one story cannot set it. Set it in cueline.json.
```

`[CuelineSetting]` can set only what may differ from film to film. The keys come from the same table
the run uses, so the build and the run agree.

<a id="cue011"></a>
### CUE011: the setting cannot take the value

```
"encoding.crf" is a number, written with a dot: "0.5" — and "ten" is not.
"guide.html" is true or false, and "yes" is not.
"look.bumper" takes JSON — an object or a list, as cueline.json would write it — and "{ seconds" is not: ...
```

<a id="cue020"></a>
### CUE020: the line does not exist

```
Story "add-company": No line is called "internal" in "lines" of cueline.json. Did you mean "internals"? It has: help, internals.
```

The error points at the `Line = ...` argument.

<a id="cue021"></a>
### CUE021: two stories of one line have the same Order

```
Stories "add-company" and "add-customer" in line "help" have the same Order 30: {number} would give both films one number, and nothing says which comes first. Give one of them another Order.
```

This is checked only where `Order` numbers the films: in a project with `"lines"`, or one whose
`paths.film` uses `{number}`. `Order = 0`, a negative Order, or no Order at all, may repeat. Stories in different lines may share a number.

## For contributors

The checks live in `src/core/Cueline/Artifacts/Checks/`. That source is compiled into `Cueline`
and, linked, into `src/core/Cueline.Analyzers` (netstandard2.0, the target a compiler can load). The analyzer
can't reference the net10 `ConfigKeys`, so it reads the keys from `GeneratedSettingKeys.cs`. That file is
generated from `ConfigKeys` and checked against it by `StoryAnalyzerTests`. After adding a setting, run the
tests once with `REGENERATE_KEY_TABLE=1` and commit the regenerated file.
