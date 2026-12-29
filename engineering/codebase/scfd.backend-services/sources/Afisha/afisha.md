# ScfdAdapters.Afisha

Afisha.uz source reader for SCFD. `AfishaSourceAdapter` declares the source's web steps;
`AfishaCaptureReader` discovers visible category/article links and reads event evidence from the public HTML.
The package references SCFD's contract and AngleSharp, and performs no network I/O itself.

The host binds these types to `afisha_website` with `AddScfdWebBroker<AfishaSourceAdapter, AfishaCaptureReader>(key)`.
Afisha category pages are moving windows; they never prove complete enumeration. Discovery follows visible public
links, not Afisha's robots-disallowed `/api`, `/_next` or search endpoints. No browser script is evaluated.
A section's listing leads only to its own category's listing pages, never to the sibling sections its navigation links;
the `/ru` home page leads to every section.

Article identity is its canonical URL. Source JSON-LD and embedded event schedules establish event dates; the
article's publication date remains separate. Event projections retain ticket/participation evidence without treating
a visitor ticket as seller or designer admission. Editorial articles remain articles, and malformed or missing event
dates remain unknown. Images and registration links remain source references; the reader submits nothing.

Afisha names one picture at several sizes, `/uploads/media/<year>/<month>/<32 hex digits>_s|_m|_l.<type>`. A post keeps
one address of each, the largest the page or its JSON-LD event names (an address with no size letter is the original), at
the place the page first shows it. Any other address is a picture of its own, a file name that just ends in `_m` too.

A link check counts an article as live only when its own page answers with a title and no canonical naming another
page of the Russian edition; a redirect to a section, the home page or another article is inconclusive, and a direct
404 or 410 retires it.

It references SCFD's contract project in this repository and ships inside the service image.

## Declaration

`AfishaContentPackage.Declaration` declares Afisha as data: the organization, brand and publisher `afisha` ("Afisha Uzbekistan")
and one source `afisha_website` (name `Afisha`, `https://www.afisha.uz/`, platform `Other`, read method `Page`) that both of
Afisha's reader channels use, with the logo embedded (`Declarations/afisha.svg`). `AddAfishaContentPackage` registers it as one
`ContentPackageDeclaration` of the set a consumer resolves; a second call adds nothing.

## Pipeline plan

`AfishaPipelinePlan.Declaration` declares `fashion` and `exhibitions` as [pipeline targets](../../packages/Abstractions/README.md#pipeline-plans)
of `afisha_website`, in the Russian edition. `concerts` stays a supported section and is no target. Both capture at 01:00,
07:00, 13:00 and 19:00 Tashkent time and check every 24 hours. `AddOcharoEventContentSources` registers the plan beside
Afisha's broker and package, and the startup sync writes the pipelines. A listing's article is discovered under its canonical
URL, the key its capture stores, so a follow-up does not fetch an article a capture run already stored.

## Reader notes

- `AfishaEventProjector` completes the page's JSON-LD place with the schedule's city: Afisha's JSON-LD writes the address as one string, so the shared rules see a venue and an address but no city.
- The schedule's place supplies the city, and its street when the page's address is that string.
- A schedule naming another venue leaves the page's place untouched.
- A link check's evidence is about the requested article, whatever key the item carries (a link's canonical URL or a discovery's `url:<sha>`); only the article's own page answers for it.
