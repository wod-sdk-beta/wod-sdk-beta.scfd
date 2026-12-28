import { computed } from 'vue';
import { CatalogStatus, ContentSourceReadinessType, WorkType } from '../../contracts';
import type { ActionStore } from './ActionStore';
import type { ConsolePool } from './ConsolePool';
import { contentSourceSections, sameSection, type ContentSourceSection } from './ContentSourceSections';

/** The workspace's sources: what each is, its sections and publisher, and the switches of the instance's catalog. */
export function createContentSourcesStore(pool: ConsolePool, { mutate }: ActionStore) {
  const { capabilities } = pool;
  const { data: sources } = pool.sources;
  const { data: overviews } = pool.overviews;
  const { data: publishers } = pool.publishers;
  const { data: catalog } = pool.catalog;

  /** The registered sources this instance has not turned on: never turned on, or turned off. */
  const availableCount = computed(() => catalog.value.filter((entry) => entry.status !== CatalogStatus.On).length);

  function contentSourceOf(id: string) {
    return sources.value.find((item) => item.id === id);
  }

  /** The source as the Sources area shows it: sections, last collection and health. */
  function overviewOf(contentSourceId: string) {
    return overviews.value.find((item) => item.contentSourceId === contentSourceId);
  }

  function publisherOf(contentPublisherId?: string) {
    return contentPublisherId ? publishers.value.find((item) => item.id === contentPublisherId) : undefined;
  }

  /** A source's name: the overview's, else the registry's. */
  function sourceName(contentSourceId: string) {
    const source = contentSourceOf(contentSourceId);
    return overviewOf(contentSourceId)?.name ?? source?.name ?? 'Source';
  }

  /** The sections a source's adapter lists, on a runtime that enforces them. */
  function sectionsOf(contentSourceId: string) {
    return contentSourceSections(capabilities.value[contentSourceId]);
  }

  /** The adapter section a URL belongs to, if any. */
  function adapterSectionOf(contentSourceId: string, url?: string): ContentSourceSection | undefined {
    return url ? sectionsOf(contentSourceId).find((section) => sameSection(url, section.url)) : undefined;
  }

  /** Whether a source's adapter is configured here and can capture. */
  function canCapture(contentSourceId: string) {
    const metadata = capabilities.value[contentSourceId];
    return (
      metadata?.configuration.readinessType === ContentSourceReadinessType.Ready &&
      metadata.workTypes.includes(WorkType.Capture)
    );
  }

  /** Turns a catalog entry on or off for this instance; a `new` entry is set up first. Resolves `true` on success. */
  async function setCatalogContentSourceTurnedOn(key: string, isTurnedOn: boolean, name?: string) {
    const label = name ?? catalog.value.find((entry) => entry.key === key)?.name ?? key;
    const done = await mutate(
      async (api, signal) => {
        const result = await api.setCatalogContentSourceTurnedOn(key, isTurnedOn, signal);
        if (result.ok && !signal.aborted)
          catalog.value = catalog.value.map((entry) => (entry.key === key ? result.value : entry));
        return result;
      },
      isTurnedOn ? `${label} is turned on.` : `${label} is turned off.`,
    );
    await pool.refreshCatalog();
    return done;
  }

  /** Sets the gap between two page reads of a source. */
  function setReadingPace(contentSourceId: string, minDelayMs: number) {
    return mutate(
      (api, signal) => api.setContentSourceReading(contentSourceId, { minDelayMs }, signal),
      `Reading pace saved: a page every ${minDelayMs / 1000} s.`,
    );
  }

  return {
    availableCount,
    contentSourceOf,
    overviewOf,
    publisherOf,
    sourceName,
    sectionsOf,
    adapterSectionOf,
    canCapture,
    setCatalogContentSourceTurnedOn,
    setReadingPace,
  };
}

export type ContentSourcesStore = ReturnType<typeof createContentSourcesStore>;
