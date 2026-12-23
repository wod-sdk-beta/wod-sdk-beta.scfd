import { RouteName } from '../../application/navigation/RouteName';
import type { ConsoleIconName } from './ConsoleIcon.vue';
import { ConsoleIconKey } from './ConsoleIconKey';

/** One place in the sidebar; its label matches its route's title. */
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
  RouteName.PipelineLogs,
  RouteName.PipelineDiscoveries,
  RouteName.PipelineRun,
  RouteName.PipelineStage,
  RouteName.PipelineStageLogs,
  RouteName.PipelineStageDiscoveries,
  RouteName.PipelineStageRun,
] as const;

/** The operator's sidebar, in order: Home, Collect, Deliver, System. */
export const ConsoleSections: readonly ConsoleSection[] = [
  { destinations: [{ label: 'Home', route: RouteName.Home, icon: ConsoleIconKey.Home }] },
  {
    label: 'Collect',
    destinations: [
      {
        label: 'Content sources',
        phoneLabel: 'Sources',
        route: RouteName.Sources,
        icon: ConsoleIconKey.Sources,
        within: ContentSourceRoutes,
      },
      { label: 'Available', route: RouteName.Available, icon: ConsoleIconKey.Available, operatorOnly: true },
      { label: 'Pipelines', route: RouteName.Pipelines, icon: ConsoleIconKey.Pipelines, within: PipelineRoutes },
      { label: 'Subjects', route: RouteName.Subjects, icon: ConsoleIconKey.Subjects, within: [RouteName.Subject] },
    ],
  },
  {
    label: 'Deliver',
    destinations: [{ label: 'Subscribers', route: RouteName.Subscribers, icon: ConsoleIconKey.Subscribers }],
  },
  {
    label: 'System',
    destinations: [
      { label: 'Access', route: RouteName.Access, icon: ConsoleIconKey.Access },
      { label: 'Media', route: RouteName.Media, icon: ConsoleIconKey.Media, operatorOnly: true },
    ],
  },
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
