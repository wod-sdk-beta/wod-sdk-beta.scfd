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
import type { ReadMethod } from './SourceWords';

/**
 * The glyphs of the post pills, each a `lucide-vue-next` component. `PillIcon` renders one through the SDK `Icon`, so
 * every pill draws at the one icon stroke; a glyph is never pasted as a path.
 */
export const Glyphs = {
  event: Calendar,
  article: Newspaper,
  other: FileText,
  offer: Tag,
  exhibition: ImageIcon,
  fashion: Shirt,
  theatre: Drama,
  concert: Music,
  section: Folder,
  language: Languages,
  history: History,
  collected: FolderDown,
  posted: FilePlus,
  deleted: FileX,
  clock: Clock,
  all: List,
  active: CircleCheck,
  attention: TriangleAlert,
  external: ArrowUpRight,
  arrowRight: ArrowRight,
  site: Globe,
  telegram: Send,
  instagram: Instagram,
  social: MessageSquare,
  branch: House,
  group: Network,
} as const;

export type GlyphName = keyof typeof Glyphs;

/** The glyph of a post's kind: `event`, `article`, an `offer` on a marketplace, else the catch-all dots. */
export function kindGlyphOf(kind: string): GlyphName {
  if (kind === 'event') return 'event';
  if (kind === 'article' || kind === 'news' || kind === 'post') return 'article';
  if (kind === 'offer' || kind === 'listing' || kind === 'ad') return 'offer';
  return 'other';
}

/**
 * The glyph of a section, from the topic its name carries: exhibitions, fashion, theatre, concerts, events; any other
 * name gets the folder. The adapter's section list carries a name only, so the topic is read from it.
 */
export function sectionGlyphOf(name: string): GlyphName {
  const topic = name.toLowerCase();
  if (/exhibit|gallery|museum|art\b/.test(topic)) return 'exhibition';
  if (/fashion|style|wear|clothes/.test(topic)) return 'fashion';
  if (/theat|drama|opera|ballet/.test(topic)) return 'theatre';
  if (/concert|music|festival|live/.test(topic)) return 'concert';
  if (/event|show|afisha|what.?s on/.test(topic)) return 'event';
  return 'section';
}

/** The glyph of how a source is read, for a source pill. */
export function readMethodGlyphOf(method: ReadMethod): GlyphName {
  return method;
}
