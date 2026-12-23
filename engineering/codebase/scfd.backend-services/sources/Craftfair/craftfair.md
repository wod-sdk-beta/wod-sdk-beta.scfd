# Craftfair / Hunarmand source

Public event-list discovery and individual event/call reading, including application status and deadlines. The preset requests English labels; original body text is preserved. Unknown event dates, fees and eligibility stay unknown. A registration countdown is never used as the event date.

No host registers it; the Ocharo registry routes it ([module.md](../Module/module.md)). No HTTP, registration submission or
model call occurs inside the reader. Only observed public listing links are followed; directory coverage is a window.

Event dates read as `d Month, yyyy`, `d - d Month, yyyy` and ranges that cross a month or year end (`28 February - 2 March, 2026`, `30 December, 2026 - 2 January, 2027`); with one printed year, a December–January range starts in the year before.

Fetches and redirects stay on `/events` and `/events/{slug}`. An events list with neither event cards nor an explicit empty state fails as markup drift; the empty-state markup is not yet observed live, since the site answers automated reads with a challenge. A link check counts a call as live only when its own page answers with its title and event panel; a redirect to the list or another call is inconclusive, and a direct 404 or 410 retires it.
