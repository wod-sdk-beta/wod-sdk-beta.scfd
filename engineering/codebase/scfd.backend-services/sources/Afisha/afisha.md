# ScfdAdapters.Afisha

Afisha.uz source reader for SCFD. `AfishaSourceAdapter` declares the source's web steps;
`AfishaCaptureReader` discovers visible category/article links and reads event evidence from the public HTML.
The package references SCFD's contract and AngleSharp, and performs no network I/O itself.

The host binds these types with `AddScfdWebBroker<AfishaSourceAdapter, AfishaCaptureReader>()`.
Afisha category pages are moving windows; they never prove complete enumeration. Discovery follows visible public
links, not Afisha's robots-disallowed `/api`, `/_next` or search endpoints. No browser script is evaluated.
A section's listing leads only to its own category's listing pages, never to the sibling sections its navigation links;
the `/ru` home page leads to every section.

Article identity is its canonical URL. Source JSON-LD and embedded event schedules establish event dates; the
article's publication date remains separate. Event projections retain ticket/participation evidence without treating
a visitor ticket as seller or designer admission. Editorial articles remain articles, and malformed or missing event
dates remain unknown. Images and registration links remain source references; the reader submits nothing.

A link check counts an article as live only when its own page answers with a title and no canonical naming another
page of the Russian edition; a redirect to a section, the home page or another article is inconclusive, and a direct
404 or 410 retires it.

It references SCFD's contract project in this repository and ships inside the service image.
