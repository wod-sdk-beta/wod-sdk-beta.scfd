# ScfdAdapters.Caex

Reads the public CAEx calendar as a bounded venue window. Each event has its first-party detail
URL as its source identity, with the calendar and the printed date label retained as evidence.
Organizer websites are evidence links; the reader does not fetch them or infer vendor access.

Date labels read as `Month d, yyyy`, `Month d–d, yyyy`, `d Month, yyyy` and ranges that cross a month or year end
(`Month d – Month d, yyyy`, `Month d, yyyy – Month d, yyyy`); with one printed year, a December–January range starts
in the year before. A calendar whose query block lists no posts reads as empty; a page without that block, or whose
posts carry no recognisable row, fails as markup drift. Unreadable rows beside readable ones add `rows_skipped`.
