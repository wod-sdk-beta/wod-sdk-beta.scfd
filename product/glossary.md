# Glossary

*Last updated: 2026-12-29*

One term per concept across the UI, the contracts and the docs. Terms still being settled are tracked in the active
version doc's Terminology iteration; code renames follow the rename sweep.

## Sources

| Term | Is | Code |
|---|---|---|
| content source | one website or account SCFD reads; a website's catalog sections are its pipelines, not sources | `ContentSource` |
| content publisher | the organization or brand a source belongs to; every source has one | `ContentPublisher` |

## Stages

A source runs up to three stages, in order, each as its own pipeline. The UI names a stage's pipeline by its initials
in rows, cells, chips, the sidebar and the top-bar trail, with the full words in its tooltip, and by the full words in
headings and sentences.

| Stage | Initials | What it does | Code (`WorkType`) · wire |
|---|---|---|---|
| Post Preview Capture | PPC | captures what a source's list or feed shows | `PostPreviewCapture` · `postPreviewCapture` |
| Post FollowUp Capture | PFC | optional: opens each previewed post's own page and captures the rest | `PostFollowUpCapture` · `postFollowUpCapture` |
| Post Content Processing | PCP | runs the stage's processor over saved captures: a saved-reading summary or rental terms; AI tags and extraction are separate passes | `PostContentProcessing` · `postContentProcessing` |

- Migration `035-stage-names` converted the stored `discover`, `harvest` and `process` values to the new names.

- A preview is partial or full, by source (developer, 2026-11-30):
  - partial on paginated web sources (OLX, Afisha): the preview captures only the post link, and the follow-up
    capture reads the post's own page;
  - full on feed sources (Instagram, Telegram) and on Uybor's listing API: the item is the whole post, so the second stage
    has nothing to do.
- FollowUp runs only for previews that are partial, and in a later run than the preview; it is one word, so its
  initial is F (developer, 2026-11-30: "Full" would claim a post is incomplete without it).
- The service is SCFD; "harvest" names neither the service nor a stage (developer, 2026-11-29).
