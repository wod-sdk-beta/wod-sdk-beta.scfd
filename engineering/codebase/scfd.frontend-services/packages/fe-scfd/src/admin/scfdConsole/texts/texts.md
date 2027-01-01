# Texts

The words of the console, in English. Each folder holds one module that exports its words as a constant, and a template
writes no word of its own.

## Where a text lives

| Folder                                                                   | Part of the console                                                |
| ------------------------------------------------------------------------ | ------------------------------------------------------------------ |
| `shared/`                                                                | failed reads, refused actions, notices, counted nouns              |
| `dates/`                                                                 | ages, spans, measured lengths                                      |
| `runs/`                                                                  | runs, their statuses, stop reasons, kinds of work, the run audit   |
| `sources/`                                                               | source lists, publishers, a source's own page                      |
| `settings/`                                                              | a source's settings and pipelines tabs                             |
| `posts/`                                                                 | posts, filters, revisions, the activity grid                       |
| `processing/`                                                            | what the AI passes made of a post                                  |
| `subjects/`                                                              | subjects, listings, events                                         |
| `pipelines/`                                                             | pipelines, stages, discoveries                                     |
| `schedules/`                                                             | schedules, stage settings, the home page                           |
| `subscribers/` · `access/` · `connect/`                                  | the page of that name, and the sign-in card                        |
| `apps/web/src/application/texts/` `ShellTexts.ts` · `DemoAnswerTexts.ts` | the app around the panels · what the demo's made-up server answers |

- One file per folder: `posts/PostsTexts.ts` exports `PostsTexts`.
- A part writes only its own folder. A text two parts show belongs to the part that owns the word file (`RunWords`), and
  a noun many parts count belongs to `shared.counts`. What an event or a listing is made of stands in `subjects/` alone;
  `processing/` reads it there.
- `DemoAnswerTexts.ts` repeats the server's words under the server's own keys (`schedules.…`), its labels under
  `label.…`; a server test holds both equal. Only `demo.…` is the demo's own.

## Read a text

- Import the folder's constant: `const texts = PostsTexts;`, then `{{ texts.title }}`.
- Dates and spans: the functions of `DateWords.ts`. A number is `formatNumber`, a counted noun `countNoun`.
- Numbers, dates and names are written in `FormatLocale`, never the browser's locale: no `toLocaleString`.
- Sorting: `localeCompare(other, FormatLocale)`.

## Write a text

- A text is a whole sentence with its values: `openStage: (stage, section) => …`, never pieces joined in code. Facts that
  stand side by side may be joined with `·`.
- A counted text counts for itself, with its number: `countNoun(n, 'post')`.
- A failed read passes its subject alone, with a capital: `:what="texts.read.posts"` (`The posts`). `shared.notLoaded`
  puts the sentence around it.
- A value of the server (`status`, `kind`) is a key: `statuses: { active: … }`, read as
  `wordsOfCode(texts.statuses, row.status)`, which says a code with no text yet in the code's own words.
- One term, one word, everywhere. Sentence case; pills stay lower case.

## What never comes from a text

- Identity: a Vue `:key`, a `data-*` hook, an id, a route or a storage key is made of an id or a code, never of a label.
- An icon: choose it by the kind or the key, not by matching words in a label (`PostGlyphs`).
- A stored value: what goes to the server is never a label. A new pipeline goes without a name: the server names it
  after its section.
- A comparison: compare codes, not their words.
- A name, a post, a model's answer or a server's message is content: show it as it came.

## Checks

- Lint: a component of the console or of the app holds no bare text (`vue/no-bare-strings-in-template`).
- Tests: `ConsoleTexts.test.ts` and `ShellTexts.test.ts` find an empty text and one that lost a value.
