import {
  ArrowRight,
  ArrowUpRight,
  Calendar,
  CircleCheck,
  Clock,
  Drama,
  FileText,
  FilePlus,
  FileX,
  Folder,
  FolderDown,
  Globe,
  History,
  House,
  ImageIcon,
  Instagram,
  Languages,
  List,
  MessageSquare,
  Music,
  Network,
  Newspaper,
  Send,
  Shirt,
  Tag,
  TriangleAlert,
} from 'lucide-vue-next';
import type { ReadMethod } from './PostSourceWords';

/** Defines the glyph of a post pill; each member keys one `lucide-vue-next` component in {@link Glyphs}. */
export const Glyph = {
  /** Refers to a calendar, for an event. */
  Event: 'event',
  /** Refers to a newspaper, for an article. */
  Article: 'article',
  /** Refers to a sheet, the catch-all kind. */
  Other: 'other',
  /** Refers to a tag, for an offer. */
  Offer: 'offer',
  /** Refers to a picture, for an exhibition. */
  Exhibition: 'exhibition',
  /** Refers to a shirt, for fashion. */
  Fashion: 'fashion',
  /** Refers to masks, for theatre. */
  Theatre: 'theatre',
  /** Refers to a note, for a concert. */
  Concert: 'concert',
  /** Refers to a folder, for a section. */
  Section: 'section',
  /** Refers to a language mark. */
  Language: 'language',
  /** Refers to a clock face with a return arrow, for history. */
  History: 'history',
  /** Refers to a folder with an arrow, for a collected post. */
  Collected: 'collected',
  /** Refers to a sheet with a plus, for a posted post. */
  Posted: 'posted',
  /** Refers to a sheet with a cross, for a deleted post. */
  Deleted: 'deleted',
  /** Refers to a clock. */
  Clock: 'clock',
  /** Refers to a list, for every item. */
  All: 'all',
  /** Refers to a checked circle, for the active state. */
  Active: 'active',
  /** Refers to a warning triangle. */
  Attention: 'attention',
  /** Refers to an arrow out of a box, for an outside link. */
  External: 'external',
  /** Refers to an arrow pointing right. */
  ArrowRight: 'arrowRight',
  /** Refers to a globe, for a site. */
  Site: 'site',
  /** Refers to a paper plane, for Telegram. */
  Telegram: 'telegram',
  /** Refers to the Instagram mark. */
  Instagram: 'instagram',
  /** Refers to a speech bubble, for a social source. */
  Social: 'social',
  /** Refers to a house, for a branch. */
  Branch: 'branch',
  /** Refers to a network, for a publisher. */
  Publisher: 'publisher',
} as const;

export type Glyph = (typeof Glyph)[keyof typeof Glyph];

/**
 * The glyphs of the post pills, each a `lucide-vue-next` component. `PillIcon` renders one through the SDK `Icon`, so
 * every pill draws at the one icon stroke; a glyph is never pasted as a path.
 */
export const Glyphs = {
  [Glyph.Event]: Calendar,
  [Glyph.Article]: Newspaper,
  [Glyph.Other]: FileText,
  [Glyph.Offer]: Tag,
  [Glyph.Exhibition]: ImageIcon,
  [Glyph.Fashion]: Shirt,
  [Glyph.Theatre]: Drama,
  [Glyph.Concert]: Music,
  [Glyph.Section]: Folder,
  [Glyph.Language]: Languages,
  [Glyph.History]: History,
  [Glyph.Collected]: FolderDown,
  [Glyph.Posted]: FilePlus,
  [Glyph.Deleted]: FileX,
  [Glyph.Clock]: Clock,
  [Glyph.All]: List,
  [Glyph.Active]: CircleCheck,
  [Glyph.Attention]: TriangleAlert,
  [Glyph.External]: ArrowUpRight,
  [Glyph.ArrowRight]: ArrowRight,
  [Glyph.Site]: Globe,
  [Glyph.Telegram]: Send,
  [Glyph.Instagram]: Instagram,
  [Glyph.Social]: MessageSquare,
  [Glyph.Branch]: House,
  [Glyph.Publisher]: Network,
} as const satisfies Record<Glyph, unknown>;

export type GlyphName = Glyph;

/** Defines the kind a post or a subject reports; adapters spell one kind more than one way. */
export const ReportedKind = {
  /** Refers to a dated event. */
  Event: 'event',
  /** Refers to an article. */
  Article: 'article',
  /** Refers to a news item, an article by another name. */
  News: 'news',
  /** Refers to a plain post, an article by another name. */
  Post: 'post',
  /** Refers to an offer on a marketplace. */
  Offer: 'offer',
  /** Refers to a listing, an offer by another name. */
  Listing: 'listing',
  /** Refers to an advert, an offer by another name. */
  Ad: 'ad',
  /** Refers to any other kind. */
  Other: 'other',
} as const;

export type ReportedKind = (typeof ReportedKind)[keyof typeof ReportedKind];

/** The kinds an article glyph stands for. @internal */
const ArticleKinds: ReadonlySet<string> = new Set([ReportedKind.Article, ReportedKind.News, ReportedKind.Post]);

/** The kinds an offer glyph stands for. @internal */
const OfferKinds: ReadonlySet<string> = new Set([ReportedKind.Offer, ReportedKind.Listing, ReportedKind.Ad]);

/** The name of a section about exhibitions. @internal */
const ExhibitionTopic = /exhibit|gallery|museum|art\b/;

/** The name of a section about fashion. @internal */
const FashionTopic = /fashion|style|wear|clothes/;

/** The name of a section about theatre. @internal */
const TheatreTopic = /theat|drama|opera|ballet/;

/** The name of a section about concerts. @internal */
const ConcertTopic = /concert|music|festival|live/;

/** The name of a section about events. @internal */
const EventTopic = /event|show|afisha|what.?s on/;

/**
 * The glyph of a post's kind: `event`, `article`, an `offer` on a marketplace, else the catch-all dots. The kind is the
 * adapter's own word, so any text is accepted and an unknown one gets the catch-all.
 */
export function kindGlyphOf(kind: string): GlyphName {
  if (kind === ReportedKind.Event) return Glyph.Event;
  if (ArticleKinds.has(kind)) return Glyph.Article;
  if (OfferKinds.has(kind)) return Glyph.Offer;
  return Glyph.Other;
}

/**
 * The glyph of a section, from the topic its name carries: exhibitions, fashion, theatre, concerts, events; any other
 * name gets the folder. The adapter's section list carries a name only, so the topic is read from it.
 */
export function sectionGlyphOf(name: string): GlyphName {
  const topic = name.toLowerCase();
  if (ExhibitionTopic.test(topic)) return Glyph.Exhibition;
  if (FashionTopic.test(topic)) return Glyph.Fashion;
  if (TheatreTopic.test(topic)) return Glyph.Theatre;
  if (ConcertTopic.test(topic)) return Glyph.Concert;
  if (EventTopic.test(topic)) return Glyph.Event;
  return Glyph.Section;
}

/** The glyph of how a source is read, for a source pill. */
export function readMethodGlyphOf(method: ReadMethod): GlyphName {
  return method;
}
