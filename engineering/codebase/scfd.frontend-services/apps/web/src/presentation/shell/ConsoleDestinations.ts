import { shellTexts } from '../../application/language/ShellLanguage';
import type { ShellPage } from '../../application/language/texts/EnglishShell';
import { RouteName } from '../../application/navigation/RouteName';
import type { ConsoleIconName } from './ConsoleIcon.vue';
import { ConsoleIconKey } from './ConsoleIconKey';

/** One place in the sidebar; its label is its route's title, read at each use so it follows the language. */
export interface ConsoleDestination {
  readonly label: string;
  /** A shorter label for the phone's bottom bar, where the full one would be cut. */
  readonly phoneLabel?: string;
  /** The route the destination opens, by its id. */
  readonly route: RouteName;
  readonly icon: ConsoleIconName;
  /** Other routes that belong to this destination, such as one source under Sources. */
  readonly within?: readonly RouteName[];
  /** Shown only to a session that operates SCFD. */
  readonly operatorOnly?: boolean;
}

/** One group of destinations — SCFD's own flow, from source to subscriber. */
export interface ConsoleSection {
  /** The group's heading; absent for a group with no heading row, such as Home alone at the top. */
  readonly label?: string;
  readonly destinations: readonly ConsoleDestination[];
}

/** The routes of one source's page: Overview, its tabs, and one of its posts. */
export const ContentSourceRoutes = [
  RouteName.Source,
  RouteName.ContentSourcePosts,
  RouteName.ContentSourceProcessed,
  RouteName.ContentSourceProcessedPost,
  RouteName.ContentSourcePost,
  RouteName.ContentSourcePipelines,
  RouteName.ContentSourceRun,
  RouteName.ContentSourceRuns,
  RouteName.ContentSourceSettings,
] as const;

/** The routed views of a pipeline and its stages. */
export const PipelineRoutes = [
  RouteName.Pipeline,
  RouteName.PipelineCanvas,
  RouteName.PipelineOverview,
  RouteName.PipelineLogs,
  RouteName.PipelineDiscoveries,
  RouteName.PipelineRun,
  RouteName.PipelineStage,
  RouteName.PipelineStageCanvas,
  RouteName.PipelineStageOverview,
  RouteName.PipelineStageLogs,
  RouteName.PipelineStageDiscoveries,
  RouteName.PipelineStageRun,
] as const;

/** What a destination has beside its page, route and icon. @internal */
interface DestinationOptions extends Pick<ConsoleDestination, 'within' | 'operatorOnly'> {
  readonly phoneText?: 'sourcesShort';
}

/** A destination whose labels are read at each use, so they follow the language. @internal */
function destination(
  page: ShellPage,
  route: RouteName,
  icon: ConsoleIconName,
  { phoneText, ...rest }: DestinationOptions = {},
): ConsoleDestination {
  return {
    ...rest,
    route,
    icon,
    get label() {
      return shellTexts().pages[page].title;
    },
    get phoneLabel() {
      return phoneText && shellTexts().nav[phoneText];
    },
  };
}

/** A headed group, its heading read at each use too. @internal */
function group(heading: 'collect' | 'deliver' | 'system', destinations: readonly ConsoleDestination[]): ConsoleSection {
  return {
    destinations,
    get label() {
      return shellTexts().nav[heading];
    },
  };
}

/** The operator's sidebar, in order: Home, Collect, Deliver, System. */
export const ConsoleSections: readonly ConsoleSection[] = [
  { destinations: [destination('home', RouteName.Home, ConsoleIconKey.Home)] },
  group('collect', [
    destination('sources', RouteName.Sources, ConsoleIconKey.Sources, {
      phoneText: 'sourcesShort',
      within: ContentSourceRoutes,
    }),
    destination('available', RouteName.Available, ConsoleIconKey.Available, { operatorOnly: true }),
    destination('pipelines', RouteName.Pipelines, ConsoleIconKey.Pipelines, {
      within: [...PipelineRoutes, RouteName.Run],
    }),
    destination('subjects', RouteName.Subjects, ConsoleIconKey.Subjects, { within: [RouteName.Subject] }),
  ]),
  group('deliver', [destination('subscribers', RouteName.Subscribers, ConsoleIconKey.Subscribers)]),
  group('system', [
    destination('access', RouteName.Access, ConsoleIconKey.Access),
    destination('media', RouteName.Media, ConsoleIconKey.Media, { operatorOnly: true }),
  ]),
];

/** The four routes the phone's bottom bar links to; More holds the rest. */
export const PhoneDestinationRoutes = [
  RouteName.Home,
  RouteName.Sources,
  RouteName.Pipelines,
  RouteName.Subjects,
] as const;

/** Finds the section and destination a route belongs to. */
export function destinationOf(route: string) {
  for (const section of ConsoleSections) {
    const destination = section.destinations.find(
      (item) => item.route === route || (item.within as readonly string[] | undefined)?.includes(route),
    );
    if (destination) return { section, destination };
  }
  return undefined;
}

/** Whether a route is one source's page or one of its tabs. */
export function isContentSourceRoute(route: string) {
  return (ContentSourceRoutes as readonly string[]).includes(route);
}

export function isPipelineRoute(route: string) {
  return (PipelineRoutes as readonly string[]).includes(route);
}
