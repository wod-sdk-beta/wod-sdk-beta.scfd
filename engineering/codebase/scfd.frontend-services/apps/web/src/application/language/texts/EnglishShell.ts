import { EnglishDemo } from './EnglishDemo';

/** Contains the English words of the app around the console's panels: its pages, navigation, session and demo. */
export const EnglishShell = {
  /** Each page by the route's id: its title, and the line under it where the page has one. */
  pages: {
    home: { title: 'Home', description: 'How the open workspace is doing: collections, failures and delivery.' },
    sources: {
      title: 'Content sources',
      description: 'The sources we can read, by publisher. Open one for its sections and posts.',
    },
    available: {
      title: 'Available',
      description: 'Turn on a registered source to start collecting it on this instance.',
    },
    pipelines: { title: 'Pipelines', description: 'Monitor runs and open a pipeline to inspect its stages.' },
    subjects: {
      title: 'Subjects',
      description: 'The events and listings posts are about, each across its years and sources.',
    },
    subscribers: {
      title: 'Subscribers',
      description: 'The products that receive posts, and the source and section each one follows.',
    },
    access: { title: 'Access', description: 'What this session may do, and the workspaces it sees.' },
    media: { title: 'Media', description: 'The image sizes made for newly collected post photos.' },
  },
  /** The names of pages inside a source, a pipeline or a subject. */
  source: 'Source',
  posts: 'Posts',
  post: 'Post',
  processed: 'Processed',
  processedPost: 'Processed post',
  runs: 'Runs',
  runAudit: 'Run audit',
  settings: 'Settings',
  pipelines: 'Pipelines',
  pipeline: 'Pipeline',
  stage: 'Stage details',
  canvas: 'Canvas',
  overview: 'Overview',
  logs: 'Logs',
  discoveries: 'Discoveries',
  subject: 'Subject',
  nav: {
    label: 'Console',
    collect: 'Collect',
    deliver: 'Deliver',
    system: 'System',
    home: 'SCFD home',
    /** Shorter than the page's title, for the phone's bottom bar. */
    sourcesShort: 'Sources',
    more: 'More',
    phone: 'Console navigation',
    trail: 'Breadcrumb',
    openSource: 'Open source',
    otherPublisher: 'Other',
    allSourcesOf: (publisher: string) => `${publisher}: all its sources`,
    openStage: (stage: string, section: string) => `Open ${stage} pipeline for ${section}`,
    openPipelines: (section: string) => `Open ${section} pipelines`,
    stagePipeline: (stage: string) => `${stage} pipeline`,
  },
  view: { label: 'View', cards: 'Cards', rows: 'Rows' },
  account: {
    demoName: 'Demo operator',
    demo: 'Synthetic data in this tab',
    operator: 'SCFD operator',
    member: 'Subscriber member',
    apiKey: 'Connected with an API key',
    disconnect: 'Disconnect',
    unnamed: 'Signed in',
  },
  /** What the version list names. */
  versions: { console: 'Console', api: 'API', appVersion: 'App version', apiVersion: 'API version' },
  session: {
    loading: 'Loading your workspace…',
    again: 'Try again',
    ended: 'Your session has ended. Sign in again.',
    notVerified: 'SCFD could not verify your session. Try again.',
    noAccess: 'Your account has no access to this SCFD workspace. Contact your organization administrator.',
    signOutFailed: 'Sign-out could not finish. Try again.',
    languageNotLoaded: 'The language could not be loaded. Reload the page and try again.',
  },
  demoServer: EnglishDemo,
  demo: {
    label: 'Demo mode',
    notice: 'Demo · synthetic data in this tab · no backend or source connections',
    reset: 'Reset demo',
  },
};

/** The shape every language of these texts has. */
export type ShellTexts = typeof EnglishShell;

/** A page the navigation links to. */
export type ShellPage = keyof ShellTexts['pages'];

/** A text of the shell that is one string: the name of a tab or of a detail page. */
export type ShellTitle = { [Key in keyof ShellTexts]: ShellTexts[Key] extends string ? Key : never }[keyof ShellTexts];
