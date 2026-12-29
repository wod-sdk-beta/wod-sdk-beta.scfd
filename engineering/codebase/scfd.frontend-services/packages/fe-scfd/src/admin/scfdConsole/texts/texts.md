# Texts

The words of the console in English, Russian and Uzbek. English is the source; the other two must have its shape, so a
missing or misspelt text does not compile. English ships in the main bundle, Russian and Uzbek as a chunk each.

## Where a text lives

| Folder                                                              | Part of the console                                                |
| ------------------------------------------------------------------- | ------------------------------------------------------------------ |
| `shared/`                                                           | failed reads, refused actions, notices, counted nouns              |
| `dates/`                                                            | ages, spans, measured lengths                                      |
| `runs/`                                                             | runs, their statuses, stop reasons, kinds of work, the run audit   |
| `sources/`                                                          | source lists, publishers, a source's own page                      |
| `settings/`                                                         | a source's settings and pipelines tabs                             |
| `posts/`                                                            | posts, filters, revisions, the activity grid                       |
| `processing/`                                                       | what the AI passes made of a post                                  |
| `subjects/`                                                         | subjects, listings, events                                         |
| `pipelines/`                                                        | pipelines, stages, discoveries                                     |
| `schedules/`                                                        | schedules, stage settings, the home page                           |
| `subscribers/` · `access/` · `connect/`                             | the page of that name, and the sign-in card                        |
| `apps/web/src/application/language/texts/` `*Shell.ts` · `*Demo.ts` | the app around the panels · what the demo's made-up server answers |

- One file per folder and language: `posts/EnglishPosts.ts`, `posts/RussianPosts.ts`, `posts/UzbekPosts.ts`.
- `EnglishTexts.ts`, `RussianTexts.ts` and `UzbekTexts.ts` hold one line per folder; every folder is there already.
- A part writes only its own folder. A text two parts show belongs to the part that owns the word file (`RunWords`), and
  a noun many parts count belongs to `shared.counts`. What an event or a listing is made of stands in `subjects/` alone;
  `processing/` reads it there.
- `*Demo.ts` repeats the server's words under the server's own keys (`schedules.…`), its labels under `label.…`; a server
  test holds both equal. Only `demo.…` is the demo's own.

## Read a text

- In a component: `const texts = computed(() => consoleTexts().posts);`, then `{{ texts.title }}`.
- In a plain function or a store: `consoleTexts().posts.title` inside the function, at the call.
- Never at import: `const tabs = [{ label: … }]` becomes a function, a `computed`, or for a table other files import by
  name `consoleTable((texts) => texts.runs.work)`, which reads as the same object and follows the language. Read it by its
  keys: a copy (`{ ...table }`) keeps the language it was made in.
- Dates, numbers and money: the functions of `DateWords.ts`; `formatNumber` and `formatMoney` with `consoleLocale()`.
  Never `Intl` or `toLocaleString`: Chrome has no Uzbek and writes `M11 9` and `12,500.5` for it.
- A sentence kept in a ref keeps its language: keep what it is made of, or a function that says it. A toast stays as it
  was said.
- The server words its own answers by `Accept-Language`. The session reads its lists again in a new language; a page that
  reads for itself calls `useLanguageRead(read)`, or `useLanguageListRead` for a long list, which reads the loaded items
  again in place. The old answer stays until the new one lands, so scroll, filters and drafts stay too.
- Sorting and lower case: `localeCompare(other, consoleLocale())`, `toLocaleLowerCase(consoleLocale())`.

## Write a text

- A text is a whole sentence with its values: `openStage: (stage, section) => …`, never pieces joined in code. Facts that
  stand side by side may be joined with `·`.
- A counted text counts for itself, with its number: `countEnglish(n, 'post')`, `countUzbek(n, 'post')`, and in Russian
  the forms after 1, 2 and 5: `countRussian(n, 'час', 'часа', 'часов')`. A unit of measure takes no `ta`: `5 daqiqa`.
- A thing named by its place is `uzbekOrdinal(2, 'sahifa')` in Uzbek: `2-sahifa` never breaks after its hyphen.
- A verb or an adjective beside a count goes inside the same text, since Russian changes it too:
  `russianNoun(n, 'собрана', 'собраны', 'собрано')`.
- A failed read passes its subject alone: `:what="texts.read.posts"`, in the nominative with a capital (`The posts`,
  `Публикации`, `Postlar`). `shared.notLoaded` puts the sentence around it; Russian and Uzbek set the subject before a
  colon, so nothing agrees with it.
- A value of the server (`status`, `kind`) is a key: `statuses: { active: … }`, read as
  `wordsOfCode(texts.statuses, row.status)`, which says a code with no text yet in the code's own words.
- A participle agrees with its noun in Russian, so one English word beside two nouns is two texts: `источник приостановлен`,
  `задача приостановлена`.
- English keeps its wording to the letter: the tests that read it prove the move.

## What never comes from a text

- Identity: a Vue `:key`, a `data-*` hook, an id, a route or a storage key is made of an id or a code, never of a label.
- An icon: choose it by the kind or the key, not by matching words in a label (`PostGlyphs`).
- A stored value: what goes to the server reads the same for every reader. A new pipeline goes without a name: the
  server names it after its section.
- A comparison: compare codes, not their words.
- A name, a post, a model's answer or a server's message is content: show it as it came.

## Move a file

1. Take the file's strings, attributes and template literals included (`title`, `aria-label`, `placeholder`, `what`).
2. Put them in the part's English file, named by meaning (`none`, `loading`, `created`), with a one-line comment only
   where the use is not plain. Then write Russian and Uzbek; the compiler lists what is missing.
3. Read them in the file with `consoleTexts()`. Turn module-level tables into functions or `consoleTable`.
4. Replace glued sentences by one text with values.
5. Fix what § What never comes from a text forbids.
6. Lint: a component that reads `consoleTexts` may hold no bare text (`vue/no-bare-strings-in-template`), with no list to
   edit. Test: `ConsoleTexts.test.ts` finds empty, untranslated and wrongly written texts; a text that rightly equals its
   English goes into `SameAsEnglish`, under the line of its part.
7. Look at the page in Russian and Uzbek at 1440 and 390 wide. A long word gets a shorter one, not a smaller font.

Before:

```vue
<ReadFailure what="The subscriptions" :state="state" :retry="refresh" />
<p>{{ name }} · {{ mode === 'pull' ? 'pulls its posts' : mode }} · since {{ dateOf(createdAt) }}</p>
```

After:

```ts
// subscribers/EnglishSubscribers.ts
modes: { pull: 'pulls its posts', webhook: 'webhook', both: 'both' },
since: (date: string) => `since ${date}`,
// subscribers/UzbekSubscribers.ts
modes: { pull: "postlarni o'zi oladi", webhook: 'webhook orqali oladi', both: "o'zi ham, webhook orqali ham oladi" },
since: (date) => `${date}dan beri`,
```

```vue
<ReadFailure :what="texts.read.subscriptions" :state="state" :retry="refresh" />
<p>{{ [name, texts.modes[mode], texts.since(dateOf(createdAt))].join(' · ') }}</p>
```

## Add a language

1. Add it to `UiLanguage` and `UiLanguageNames` (`to-extract/foundation/i18n`) and to `ConsoleLanguage`.
2. Add its plural rule to `PluralForms.ts`, and its dates to `DateFormatters.ts` when `Intl` writes them wrong.
3. Write its words of the SDK components, its file in every folder and its index; the compiler names each one missing.
4. Add it to `ConsoleTexts.test.ts`, `ShellLanguage.test.ts` and `Languages.browser.ts`.

## Words

One term, one word, everywhere. Uzbek is in the Latin script with the plain apostrophe (`o'`, `g'`). Buttons are
infinitives in Russian (`Сохранить`) and verbal nouns in Uzbek (`Saqlash`). Sentence case; pills stay lower case.

| English                                                     | Russian                                                    | Uzbek                                                                             |
| ----------------------------------------------------------- | ---------------------------------------------------------- | --------------------------------------------------------------------------------- |
| source (content source)                                     | источник                                                   | manba                                                                             |
| publisher                                                   | издатель                                                   | noshir                                                                            |
| platform                                                    | платформа                                                  | platforma                                                                         |
| section                                                     | раздел                                                     | bo'lim                                                                            |
| category                                                    | категория                                                  | turkum                                                                            |
| pipeline                                                    | конвейер                                                   | konveyer                                                                          |
| stage                                                       | этап                                                       | bosqich                                                                           |
| Post Preview Capture                                        | Сбор карточек                                              | Kartochkalarni yig'ish                                                            |
| Post Follow-up Capture                                      | Сбор подробностей                                          | Tafsilotlarni yig'ish                                                             |
| Post Content Processing                                     | Обработка содержимого                                      | Mazmunni qayta ishlash                                                            |
| run (noun)                                                  | запуск                                                     | ishga tushirish                                                                   |
| run now                                                     | запустить сейчас                                           | hozir ishga tushirish                                                             |
| step                                                        | шаг                                                        | qadam                                                                             |
| attempt                                                     | попытка                                                    | urinish                                                                           |
| schedule                                                    | расписание                                                 | jadval                                                                            |
| queue, queued                                               | очередь, в очереди                                         | navbat, navbatda                                                                  |
| discovery                                                   | находка                                                    | topilma                                                                           |
| capture (a stored copy)                                     | снимок                                                     | nusxa                                                                             |
| post                                                        | публикация                                                 | post                                                                              |
| listing (an ad)                                             | объявление                                                 | e'lon                                                                             |
| event (a show)                                              | мероприятие                                                | tadbir                                                                            |
| event (delivery)                                            | событие                                                    | hodisa                                                                            |
| subject                                                     | объект                                                     | obyekt                                                                            |
| duplicate                                                   | дубликат                                                   | takror                                                                            |
| merge                                                       | объединение                                                | birlashtirish                                                                     |
| revision, change                                            | версия, изменение                                          | versiya, o'zgarish                                                                |
| tag                                                         | тег                                                        | teg                                                                               |
| price                                                       | цена                                                       | narx                                                                              |
| subscription, subscriber                                    | подписка, подписчик                                        | obuna, obunachi                                                                   |
| delivery                                                    | доставка                                                   | yetkazish                                                                         |
| endpoint, address                                           | адрес                                                      | manzil                                                                            |
| workspace, tenant                                           | рабочее пространство                                       | ish maydoni                                                                       |
| access, scope                                               | доступ, право                                              | kirish, huquq                                                                     |
| API key                                                     | ключ API                                                   | API kaliti                                                                        |
| operator                                                    | оператор                                                   | operator                                                                          |
| settings                                                    | настройки                                                  | sozlamalar                                                                        |
| image policy                                                | правила изображений                                        | rasm qoidalari                                                                    |
| retention                                                   | срок хранения                                              | saqlash muddati                                                                   |
| link check                                                  | проверка ссылок                                            | havola tekshiruvi                                                                 |
| model, processor, prompt                                    | модель, обработчик, промпт                                 | model, qayta ishlovchi, prompt                                                    |
| usage, spend, budget                                        | расход, затраты, бюджет                                    | sarf, xarajat, budjet                                                             |
| pace, gap                                                   | темп, интервал                                             | sur'at, oraliq                                                                    |
| enabled / disabled                                          | включён / выключен                                         | yoqilgan / o'chirilgan                                                            |
| paused                                                      | приостановлен                                              | to'xtatib turilgan                                                                |
| running                                                     | выполняется                                                | bajarilmoqda                                                                      |
| completed / succeeded                                       | завершён / успешно                                         | tugallangan / muvaffaqiyatli                                                      |
| failed                                                      | ошибка (state), не удалось (sentence)                      | xato, amalga oshmadi                                                              |
| step: planned / pending / completed / skipped / interrupted | запланировано / ожидает / завершено / пропущено / прервано | rejalashtirilgan / kutilmoqda / tugallangan / o'tkazib yuborilgan / uzilib qolgan |
| not available                                               | недоступен                                                 | mavjud emas                                                                       |
| stale                                                       | устарело                                                   | eskirgan                                                                          |
| overview / logs                                             | обзор / журнал                                             | umumiy / jurnal                                                                   |
| retry                                                       | повторить                                                  | qayta urinish                                                                     |
| could not be loaded                                         | не удалось загрузить                                       | yuklab bo'lmadi                                                                   |
| collection (the work of a run)                              | сбор                                                       | yig'ish                                                                           |
| session, permission                                         | сеанс, право                                               | seans, huquq                                                                      |
| image, photo                                                | изображение, фото                                          | rasm                                                                              |
| stage where its name has no room                            | Карточки, Подробности, Обработка                           | Kartochkalar, Tafsilotlar, Qayta ishlash                                          |
| worker (runs queued work)                                   | обработчик заданий                                         | bajaruvchi                                                                        |
| host of SCFD, instance / host of a site                     | сервер / хост                                              | server / xost                                                                     |
| needs attention                                             | требует внимания                                           | e'tibor kerak                                                                     |
| limit                                                       | лимит                                                      | limit                                                                             |
| seen (first, last)                                          | найдено                                                    | topilgan                                                                          |
| title of a post / name of an event                          | заголовок / название                                       | sarlavha / nom                                                                    |
| in, out (of a step, of a model)                             | на входе, на выходе                                        | kirishda, chiqishda                                                               |
| trigger (what queued a run)                                 | запущен                                                    | ishga tushgan                                                                     |
| unsure (a value the model gave)                             | неясно                                                     | noaniq                                                                            |
| update, report (roles of a post)                            | обновление, репортаж                                       | yangilanish, reportaj                                                             |
| trade-fair / market (events)                                | торговая ярмарка / маркет                                  | savdo yarmarkasi / yarmarka                                                       |
| any (in a filter)                                           | любой                                                      | istalgan                                                                          |
| nothing matches                                             | подходящих … нет                                           | mos … topilmadi                                                                   |
| pace given in ms (a gap)                                    | интервал                                                   | oraliq                                                                            |
| open, current (workspace)                                   | текущее (never «открытое»)                                 | joriy (never `ochiq`)                                                             |
| browser tab                                                 | вкладка                                                    | varaq                                                                             |
| webhook                                                     | вебхук                                                     | webhook                                                                           |
| slug                                                        | код                                                        | kod                                                                               |
| scope of a pipeline (not an access scope)                   | область                                                    | qamrov                                                                            |
| waiting room                                                | виртуальная очередь                                        | virtual navbat                                                                    |
| reader, adapter (code that reads a site)                    | адаптер                                                    | adapter                                                                           |
| running, of a source                                        | идёт сбор                                                  | yig'ilmoqda                                                                       |
| trigger "run now" / "on schedule"                           | вручную / по расписанию                                    | qo'lda / jadval bo'yicha                                                          |
| posted / collected / removed (post)                         | опубликовано / собрано / удалено                           | joylangan / yig'ilgan / o'chirilgan                                               |
| predicted                                                   | прогноз                                                    | bashorat                                                                          |
| AI pass                                                     | шаг обработки                                              | qayta ishlash qadami                                                              |
| domain, topic (what a post is about)                        | категория, тема                                            | turkum, mavzu                                                                     |
| timeframe of a post (upcoming, past)                        | время                                                      | vaqt                                                                              |
| selector (which posts a subscription takes)                 | выборка                                                    | tanlama                                                                           |
| backfill                                                    | догрузка                                                   | to'ldirish                                                                        |
| collector (reads a provider)                                | адаптер                                                    | adapter                                                                           |
| AI                                                          | ИИ                                                         | AI                                                                                |
| AI runner, shared                                           | общий сервис ИИ                                            | umumiy AI xizmati                                                                 |
| AI eval bench                                               | стенд оценки ИИ                                            | AI baholash stendi                                                                |
| use case (of a model)                                       | задача ИИ                                                  | AI vazifasi                                                                       |
| work item (queued work)                                     | задание                                                    | ish                                                                               |
| step broker (carries out a step)                            | исполнитель шага                                           | ijrochi                                                                           |
| lane (of a host, of a step)                                 | очередь                                                    | navbat                                                                            |
| store (where rows live)                                     | база данных                                                | ma'lumotlar bazasi                                                                |
| target of a pipeline plan                                   | раздел                                                     | bo'lim                                                                            |
| page token / cursor                                         | токен страницы / курсор                                    | sahifa tokeni / kursor                                                            |
| page token of a search (a number)                           | номер страницы                                             | sahifa raqami                                                                     |
| model route                                                 | маршрут модели                                             | model yo'li                                                                       |
| work: capture / sweep / check                               | полный сбор / обход / проверка                             | to'liq yig'ish / aylanib chiqish / tekshiruv                                      |
| work: metrics / intake                                      | показатели / приём                                         | ko'rsatkichlar / qabul                                                            |
| marketplace / venue                                         | площадка                                                   | maydoncha / ko'rgazma maydoni                                                     |
| public (a page, a catalog, a profile)                       | общедоступный, открытый                                    | ochiq (never `ommaviy`)                                                           |
| channel preview (Telegram)                                  | открытая страница канала                                   | kanalning ochiq sahifasi                                                          |
| sale (of property)                                          | продажа                                                    | sotuv (never `savdo`)                                                             |

Names stay as they are: SCFD, OLX, Afisha, Instagram, Telegram, model and provider names, codes, ids, HTTP.
