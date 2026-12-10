# Uzexpocentre calendar

Reads the venue's English HTML exhibition calendar. Dates use the year printed immediately before the table; no date is inferred from the current year. A range that runs from December into January (`28.12-03.01`) ends in the year after the printed one. Table rowspans carry organizer, date and pavilion values to each event.

The organizer is the cell's text before its first phone, email, website or `Tel`/`Web-site` line, and the cell's
first web link is the organizer's URL; the full cell stays in `organizerRaw`.

Each row has a stable title/edition identity while retaining the real calendar URL as its source. Separate row origins prevent a shared calendar URL from merging different exhibitions. Calendar publication proves no visitor access, exhibitor availability or fee. HTML coverage remains a window; PDF-only entries need a separate reader.

Repeated titles in the same printed edition receive occurrence suffixes. The page
provides no native row IDs, so reordering otherwise indistinguishable repeated
titles cannot guarantee stable identity. Date changes and renumbering ordinary
rows do not change their keys.

The key is a hash of the printed year and the title, so a corrected title (a typo fix) starts a new post and leaves
the old one, and when one of two rows with the same title is removed, its key passes to the other.

The fetch stays on the calendar route; a redirect anywhere else is refused before it is read. A table with no
exhibition rows reads as an empty calendar; a page without its table fails as markup drift. Rows the reader no longer
recognises add `rows_skipped` to the rows it read, and the read fails when no row is readable. Every row's URL is the
calendar itself, so the adapter declares no refresh, link or check plan: the calendar is only enumerated.

## Reader notes

- The table's first row is its column header, a row one cell spans is a heading and a blank row is spacing; any other row with text is unrecognised and counts in `rows_skipped`.
