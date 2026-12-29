/** The functions the key-route suite runs inside the page, each self-contained: Playwright sends its source. */

/** One element as a run saw it: its box, its visible styles and what the declarations match on. */
export interface ElementShot {
  tag: string;
  label: string;
  role: string;
  cls: string;
  touchChange: string;
  /** Whether its content overflows its box, so a change of `overflow` can show. */
  overflows: boolean;
  box: [number, number, number, number];
  style: Record<string, string>;
}

/** What one page takes in width at one size, and what leaves it. */
export interface PageEdges {
  extents: { innerWidth: number; clientWidth: number; scrollWidth: number; mainClient: number; mainScroll: number };
  escapes: string[];
  /** When `main` scrolls sideways: the outermost boxes that reach past its right edge, which name the cause. */
  wide: string[];
}

/** One page at one size: its device class and every element by its path. */
export interface PageShot {
  deviceClass: string;
  elements: Record<string, ElementShot>;
}

/** A control whose 44px square a finger cannot fully reach. */
export interface ReachMiss {
  label: string;
  tag: string;
  role: string;
  cls: string;
  /** The role, or else the tag, of the nearest box around the control that scrolls sideways and so clips it. */
  scroller: string;
  box: string;
  /** The touch change the control's nearest `data-touch-change` declares, e.g. `dense`. */
  touchChange: string;
  own: number;
  none: number;
  /** Whether the central 24px square is all its own (WCAG 2.5.8 by spacing), what a dense list must keep. */
  core24: boolean;
  thieves: string[];
  /** The controls that take part of that central square, so the two overlap or crowd each other. */
  coreThieves: string[];
}

/** Test-only CSS for every run: no scroller draws a scrollbar, so a box differs only by our rules or the input. */
export function neutralScrollbarsScript(): string {
  return `(() => {
    const sheet = new CSSStyleSheet();
    sheet.replaceSync('* { scrollbar-width: none !important; } *::-webkit-scrollbar { display: none !important; width: 0 !important; height: 0 !important; }');
    document.adoptedStyleSheets = [...document.adoptedStyleSheets, sheet];
  })();`;
}

/** Answers every input media query as the given input, in CSS and in `matchMedia`, whatever the browser reports. */
export function inputRulesScript(mode: 'mouse' | 'touch'): string {
  return `(() => {
    const mode = ${JSON.stringify(mode)};
    const T = '(min-width: 0px)', F = '(max-width: 0px)';
    const touch = mode === 'touch';
    const map = {
      'pointer:fine': touch ? F : T, 'pointer:coarse': touch ? T : F, 'pointer:none': F,
      'hover:hover': touch ? F : T, 'hover:none': touch ? T : F,
      'any-pointer:fine': touch ? F : T, 'any-pointer:coarse': touch ? T : F, 'any-pointer:none': F,
      'any-hover:hover': touch ? F : T, 'any-hover:none': touch ? T : F,
    };
    const rewrite = (q) => q.replace(/\\(\\s*(any-pointer|any-hover|pointer|hover)\\s*:\\s*(fine|coarse|none|hover)\\s*\\)/g,
      (m, f, v) => map[f + ':' + v] ?? m);
    const original = window.matchMedia.bind(window);
    window.matchMedia = (q) => original(rewrite(String(q)));
    let rewritten = 0;
    const walk = (rules) => {
      for (const rule of rules) {
        try {
          if (rule.media && /pointer|hover/.test(rule.media.mediaText)) { rule.media.mediaText = rewrite(rule.media.mediaText); rewritten++; }
          if (rule.cssRules) walk(rule.cssRules);
        } catch {}
      }
    };
    // After a rewrite, lay \`main\` out from scratch: WebKit keeps the overflow it computed under the old media.
    window.__applyInputRules = () => {
      rewritten = 0;
      for (const sheet of document.styleSheets) { try { walk(sheet.cssRules); } catch {} }
      if (!rewritten) return;
      const main = document.querySelector('main');
      if (!main) return;
      main.style.display = 'none';
      void main.offsetWidth;
      main.style.display = '';
    };
  })();`;
}

/** A cheap fingerprint of the layout, read until two in a row agree; it ends `:0` once nothing is still on its way. */
export function layoutSignature(): string {
  const main = document.querySelector('main');
  // The browser loads a lazy image once it is near the screen; one further off would never complete.
  const isComing = (image: HTMLImageElement) =>
    !image.complete && (image.loading !== 'lazy' || image.getBoundingClientRect().top < innerHeight);
  // A floating layer follows its button one frame after the page moves.
  const layer = [...document.querySelectorAll('[role=dialog], [role=menu], [role=listbox]')].at(-1);
  const { x, y } = layer?.getBoundingClientRect() ?? { x: 0, y: 0 };
  return [
    Math.round(x),
    Math.round(y),
    document.querySelectorAll('body *').length,
    document.documentElement.scrollWidth,
    document.documentElement.scrollHeight,
    main?.scrollHeight ?? 0,
    [...document.images].filter(isComing).length +
      document.querySelectorAll('[data-view-loading]').length +
      document.getAnimations().filter((animation) => animation.playState === 'running').length,
  ].join(':');
}

/** Every element's box and visible style. */
export function shootPage(): PageShot {
  const Props = [
    'display',
    'position',
    'visibility',
    'opacity',
    'min-width',
    'min-height',
    'max-width',
    'max-height',
    'padding-top',
    'padding-right',
    'padding-bottom',
    'padding-left',
    'margin-top',
    'margin-right',
    'margin-bottom',
    'margin-left',
    'font-size',
    'line-height',
    'font-weight',
    'letter-spacing',
    'color',
    'background-color',
    'border-top-width',
    'border-right-width',
    'border-bottom-width',
    'border-left-width',
    'border-top-color',
    'box-shadow',
    'transform',
    'outline-style',
    'outline-width',
    'flex-wrap',
    'gap',
    'white-space',
    'text-decoration-line',
    'filter',
    'overflow-x',
    'overflow-y',
  ];
  const root = document.documentElement;
  const round = (value: number) => Math.round(value * 10) / 10;
  // A body child is keyed by what it is, not where it sits: portal layers join the body when first used.
  const signature = (node: Element) =>
    [
      node.tagName.toLowerCase(),
      node.id,
      node.getAttribute('class'),
      node.getAttribute('role'),
      node.getAttribute('aria-live'),
    ].join('|');
  const keyOf = (element: Element) => {
    const parts: string[] = [];
    for (let node: Element | null = element; node && node !== root; node = node.parentElement) {
      const parent = node.parentElement;
      if (parent === document.body) {
        const same = [...parent.children].filter((child) => signature(child) === signature(node));
        parts.push(`${signature(node)}#${same.indexOf(node)}`);
      } else {
        const index = parent ? Array.prototype.indexOf.call(parent.children, node) : 0;
        parts.push(`${node.tagName.toLowerCase()}:${index}`);
      }
    }
    return parts.reverse().join('>');
  };
  // A box clipped to 1px or less draws nothing, nor does anything inside it, so its styles are not compared.
  const unseen = new Map<Element, boolean>();
  const drawsNothing = (element: Element | null): boolean => {
    if (!element || element === document.body) return false;
    const known = unseen.get(element);
    if (known !== undefined) return known;
    const rect = element.getBoundingClientRect();
    const clipped = rect.width <= 1 && rect.height <= 1 && getComputedStyle(element).overflowX !== 'visible';
    const result = clipped || drawsNothing(element.parentElement);
    unseen.set(element, result);
    return result;
  };
  const elements: Record<string, ElementShot> = {};
  for (const element of document.querySelectorAll('body *')) {
    const tag = element.tagName.toLowerCase();
    if (['script', 'style', 'link'].includes(tag) || (element.closest('svg') && tag !== 'svg')) continue;
    if (drawsNothing(element)) continue;
    const computed = getComputedStyle(element);
    const style: Record<string, string> = {};
    for (const name of Props) style[name] = computed.getPropertyValue(name);
    if (/auto|scroll/.test(`${computed.overflowX} ${computed.overflowY}`)) {
      const html = element as HTMLElement;
      style.scrollbar = `${html.offsetWidth - html.clientWidth}/${html.offsetHeight - html.clientHeight}`;
    }
    const rect = element.getBoundingClientRect();
    const html = element as HTMLElement;
    elements[keyOf(element)] = {
      tag,
      label: (element.getAttribute('aria-label') ?? (element.childElementCount ? '' : element.textContent) ?? '')
        .trim()
        .slice(0, 48),
      role: element.getAttribute('role') ?? '',
      cls: element.getAttribute('class') ?? '',
      touchChange: element.closest('[data-touch-change]')?.getAttribute('data-touch-change') ?? '',
      overflows: html.scrollWidth > html.clientWidth + 1 || html.scrollHeight > html.clientHeight + 1,
      box: [round(rect.x), round(rect.y), round(rect.width), round(rect.height)],
      style,
    };
  }
  return { deviceClass: root.dataset.deviceClass ?? '', elements };
}

/** The page's extents, and the controls that leave the viewport sideways. */
export function edgesOf(): PageEdges {
  const Interactive =
    'a[href], button, input:not([type=hidden]), select, textarea, summary, [role=button], [role=tab], [role=link], [role=checkbox], [role=radio], [role=switch], [role=menuitem], [role=option]';
  const root = document.documentElement;
  const clipsSideways = (element: Element) => {
    for (let node = element.parentElement; node && node !== document.body; node = node.parentElement) {
      if (getComputedStyle(node).overflowX !== 'visible') return true;
    }
    return false;
  };
  const escapes = [...document.querySelectorAll(Interactive)]
    .filter((element) => {
      const rect = element.getBoundingClientRect();
      if (!rect.width || !rect.height || element.closest('[inert], [aria-hidden="true"]')) return false;
      if (getComputedStyle(element).visibility === 'hidden') return false;
      return (rect.left < -1 || rect.right > innerWidth + 1) && !clipsSideways(element);
    })
    .map(
      (element) =>
        `${element.tagName.toLowerCase()} "${(element.getAttribute('aria-label') ?? element.textContent ?? '').trim().slice(0, 40)}"`,
    );
  const main = document.querySelector('main');
  const wide: string[] = [];
  if (main && main.scrollWidth > main.clientWidth) {
    const edge = main.getBoundingClientRect().left + main.clientWidth + 1;
    const describe = (element: Element, what: string) =>
      `${element.tagName.toLowerCase()}${what} "${(element.getAttribute('aria-label') ?? element.textContent ?? '').trim().slice(0, 30)}" ${(element.getAttribute('class') ?? '').slice(0, 90)}`;
    for (const element of main.querySelectorAll('*')) {
      if (wide.length >= 4) break;
      const right = element.getBoundingClientRect().right;
      const parent = element.parentElement;
      if (right > edge && parent && (parent === main || parent.getBoundingClientRect().right <= edge))
        wide.push(describe(element, ` right ${Math.round(right)}`));
      for (const pseudo of ['::before', '::after']) {
        const style = getComputedStyle(element, pseudo);
        if (style.content === 'none' || style.position !== 'absolute') continue;
        const width = parseFloat(style.width);
        const center = element.getBoundingClientRect().left + element.getBoundingClientRect().width / 2;
        if (center + width / 2 > edge && right <= edge)
          wide.push(describe(element, `${pseudo} width ${Math.round(width)}`));
      }
    }
  }
  return {
    wide,
    extents: {
      innerWidth,
      clientWidth: root.clientWidth,
      scrollWidth: root.scrollWidth,
      mainClient: main?.clientWidth ?? 0,
      mainScroll: main?.scrollWidth ?? 0,
    },
    escapes,
  };
}

/** Hit-tests every visible control under touch over its 44px square; `scope`, a selector, limits it to a layer. */
export function auditReach(scope?: string): ReachMiss[] {
  const Interactive =
    'a[href], button, input:not([type=hidden]), select, textarea, summary, [role=button], [role=tab], [role=link], [role=checkbox], [role=radio], [role=switch], [role=menuitem], [role=option], [tabindex]:not([tabindex="-1"])';
  // A tap on a field's label is a tap on the field.
  const owner = (node: Element | null) => node?.closest(Interactive) ?? node?.closest('label')?.control ?? null;
  const owns = (element: Element, hit: Element | null) =>
    !!hit && (hit === element || element.contains(hit) || hit.contains(element));
  const label = (element: Element) =>
    (element.getAttribute('aria-label') ?? element.textContent ?? element.tagName)
      .trim()
      .replace(/\s+/g, ' ')
      .slice(0, 40);
  const scrolled = new Map<Element, [number, number]>();
  /** A control's box: a tick's whole label, or the card or row that a pseudo-element stretches its link over. */
  const targetOf = (element: Element) => {
    if (element.matches('[type=checkbox], [type=radio]')) return element.closest('label') ?? element;
    const { content, position, inset } = getComputedStyle(element, '::after');
    const isStretched = content !== 'none' && position === 'absolute' && inset === '0px';
    if (!isStretched || getComputedStyle(element).position !== 'static') return element;
    let around = element.parentElement;
    while (around && getComputedStyle(around).position === 'static') around = around.parentElement;
    return around ?? element;
  };
  /** The bar that holds an element in place while the page scrolls, such as a sticky filter row. */
  const barOf = (element: Element | null) => {
    let node = element;
    while (node && !/sticky|fixed/.test(getComputedStyle(node).position)) node = node.parentElement;
    return node;
  };
  const measure = (element: Element) => {
    const rect = targetOf(element).getBoundingClientRect();
    const computed = getComputedStyle(element);
    if (!rect.width || !rect.height || computed.visibility === 'hidden' || computed.pointerEvents === 'none')
      return undefined;
    if (Number(computed.opacity) === 0 || element.closest('[inert], [aria-hidden="true"]')) return undefined;
    if (rect.left < 22 || rect.top < 22 || rect.right > innerWidth - 22 || rect.bottom > innerHeight - 22)
      return undefined;
    // Likewise at an edge of a region that scrolls on past it: a scroll brings the control into the open.
    let region = element.parentElement;
    while (region && !/(auto|scroll)/.test(getComputedStyle(region).overflowY)) region = region.parentElement;
    if (region && region.scrollHeight > region.clientHeight) {
      const edges = region.getBoundingClientRect();
      const moreBelow = region.scrollTop + region.clientHeight < region.scrollHeight - 1;
      if ((region.scrollTop > 0 && rect.top < edges.top + 22) || (moreBelow && rect.bottom > edges.bottom - 22))
        return undefined;
    }
    const cx = rect.left + rect.width / 2;
    const cy = rect.top + rect.height / 2;
    // A control another layer covers at its centre (a sticky head over a scrolled row) is out of reach anyway.
    if (!owns(element, owner(document.elementFromPoint(cx, cy)))) return undefined;
    const width = Math.max(44, rect.width);
    const height = Math.max(44, rect.height);
    let own = 0;
    let none = 0;
    let isUnderBar = false;
    const thieves = new Set<string>();
    for (let i = 0; i < 9; i++) {
      for (let j = 0; j < 9; j++) {
        const top = document.elementFromPoint(
          cx - width / 2 + (width * (i + 0.5)) / 9,
          cy - height / 2 + (height * (j + 0.5)) / 9,
        );
        const bar = barOf(top);
        if (bar && !bar.contains(element)) isUnderBar = true;
        const hit = owner(top);
        if (owns(element, hit)) own++;
        else if (hit) thieves.add(label(hit));
        else none++;
      }
    }
    let core = 0;
    const coreThieves = new Set<string>();
    for (let i = 0; i < 5; i++) {
      for (let j = 0; j < 5; j++) {
        const hit = owner(document.elementFromPoint(cx - 12 + 2.4 + i * 4.8, cy - 12 + 2.4 + j * 4.8));
        if (owns(element, hit)) core++;
        else if (hit) coreThieves.add(label(hit));
      }
    }
    const ownShare = Math.round((own / 81) * 100);
    const noneShare = Math.round((none / 81) * 100);
    return {
      isUnderBar,
      pass: ownShare >= 95 || (noneShare <= 5 && core === 25),
      miss: {
        label: label(element),
        tag: element.tagName.toLowerCase(),
        role: element.getAttribute('role') ?? '',
        cls: element.getAttribute('class') ?? '',
        scroller: (() => {
          let box = element.parentElement;
          while (box && !/(auto|scroll)/.test(getComputedStyle(box).overflowX)) box = box.parentElement;
          return box ? (box.getAttribute('role') ?? box.tagName.toLowerCase()) : '';
        })(),
        box: `${Math.round(rect.width)}x${Math.round(rect.height)}`,
        touchChange: element.closest('[data-touch-change]')?.getAttribute('data-touch-change') ?? '',
        own: ownShare,
        none: noneShare,
        core24: core === 25,
        thieves: [...thieves].slice(0, 3),
        coreThieves: [...coreThieves].slice(0, 3),
      },
    };
  };
  const misses: ReachMiss[] = [];
  const root = scope ? document.querySelector(scope) : document;
  for (const element of root?.querySelectorAll(Interactive) ?? []) {
    let result = measure(element);
    if (!result || result.pass) continue;
    for (let node = element.parentElement; node; node = node.parentElement) {
      if (!scrolled.has(node)) scrolled.set(node, [node.scrollLeft, node.scrollTop]);
    }
    element.scrollIntoView({ block: 'center', inline: 'center' });
    const again = measure(element);
    // A bar that stays put covers part of it, and the page scrolls it out from under the bar.
    if ((again ?? result).isUnderBar) continue;
    result = again ?? result;
    if (!result.pass) misses.push(result.miss);
  }
  for (const [node, [left, top]] of scrolled) {
    node.scrollLeft = left;
    node.scrollTop = top;
  }
  return misses;
}

/**
 * Words and controls that a box with hidden overflow cuts, sideways or above and below. A trim with an ellipsis or a
 * line clamp is meant, and a box that scrolls brings its content into view, so neither counts; nor does content that is
 * wholly out of view.
 */
export function cutBoxes(): string[] {
  const Interactive = 'a[href], button, input:not([type=hidden]), select, textarea, summary, [role=button], [role=tab]';
  type Box = Readonly<{ start: number; end: number }>;
  const clipperOf = (element: Element, axis: 'X' | 'Y') => {
    for (let node: Element | null = element; node && node !== document.body; node = node.parentElement) {
      const style = getComputedStyle(node);
      if (style.webkitLineClamp && style.webkitLineClamp !== 'none') return;
      // A flex or grid box cuts its words without the dots that `text-overflow` asks for.
      const hasDots = style.textOverflow === 'ellipsis' && !/flex|grid/.test(style.display);
      if (axis === 'X' && hasDots) return;
      const overflow = axis === 'X' ? style.overflowX : style.overflowY;
      // A canvas that takes every finger itself pans its content into view.
      if (/auto|scroll/.test(overflow) || style.touchAction === 'none') return;
      if (overflow !== 'visible' && !(axis === 'Y' && hasDots)) return node;
    }
    return;
  };
  const isInView = (box: Box, clip: Box) => box.end > clip.start && box.start < clip.end;
  const isPast = (box: Box, clip: Box) => box.start < clip.start - 1 || box.end > clip.end + 1;
  const cut: string[] = [];
  const ruler = document.createElement('canvas').getContext('2d')!;
  for (const element of document.querySelectorAll('#root *, [role=dialog] *, [role=menu] *, [role=listbox] *')) {
    if (element.closest('[inert], [aria-hidden="true"], svg')) continue;
    if (element instanceof HTMLInputElement && element.matches(':placeholder-shown') && element.clientWidth > 1) {
      const { font, paddingLeft, paddingRight, textOverflow } = getComputedStyle(element);
      ruler.font = font;
      const room = element.clientWidth - parseFloat(paddingLeft) - parseFloat(paddingRight);
      const words = ruler.measureText(element.placeholder).width;
      if (words > room + 1 && textOverflow !== 'ellipsis')
        cut.push(`placeholder "${element.placeholder}" (${Math.round(words)} > ${Math.round(room)})`);
    }
    const texts = [...element.childNodes].filter((node) => node.nodeType === 3 && node.textContent?.trim());
    const isControl = element.matches(Interactive);
    if (!texts.length && !isControl) continue;
    if (getComputedStyle(element).visibility === 'hidden') continue;
    const lines = texts.flatMap((text) => {
      const range = document.createRange();
      range.selectNodeContents(text);
      return [...range.getClientRects()].filter((line) => line.width > 1);
    });
    const ways = (['X', 'Y'] as const).filter((axis) => {
      const clipper = clipperOf(element, axis);
      if (!clipper) return false;
      const clip = clipper.getBoundingClientRect();
      // A box of 1px or less is text kept for screen readers alone.
      if (clip.width <= 1 || clip.height <= 1) return false;
      const spanOf = (box: DOMRect, inset: number): Box =>
        axis === 'X'
          ? { start: box.left, end: box.right }
          : { start: box.top + box.height * inset, end: box.bottom - box.height * inset };
      // A line's box is taller than its letters, so a fifth of it at each end may be cut and nothing shows.
      const spans = lines.map((line) => spanOf(line, 0.2));
      if (isControl && clipper !== element) spans.push(spanOf(element.getBoundingClientRect(), 0));
      const view = spanOf(clip, 0);
      if (!spans.some((span) => isInView(span, view))) return false;
      return spans.some((span) => isPast(span, view) && (axis === 'Y' || isInView(span, view)));
    });
    for (const axis of ways) {
      const clipper = clipperOf(element, axis)!;
      cut.push(
        `${axis === 'X' ? '' : 'in height '}${element.tagName.toLowerCase()} "${(element.getAttribute('aria-label') ?? element.textContent ?? '').trim().slice(0, 40)}" in ${clipper.tagName.toLowerCase()} ${(clipper.getAttribute('class') ?? '').slice(0, 90)}`,
      );
    }
  }
  return cut;
}

/** Controls that stand off the screen with no box around them to scroll them back, as in a layer too tall for it. */
export function lostControls(): string[] {
  const Interactive =
    'a[href], button, input:not([type=hidden]), select, textarea, summary, [role=tab], [role=menuitem], [role=option]';
  const lost: string[] = [];
  for (const element of document.querySelectorAll(Interactive)) {
    if (element.closest('[inert], [aria-hidden="true"]') || getComputedStyle(element).visibility === 'hidden') continue;
    let box = element.getBoundingClientRect();
    // Text kept for screen readers alone, such as a skip link, is not on the screen at all.
    if (box.width <= 1 || box.height <= 1) continue;
    for (let node = element.parentElement; node && node !== document.body; node = node.parentElement) {
      const { overflowX, overflowY } = getComputedStyle(node);
      const isScroller =
        (/auto|scroll/.test(overflowY) && node.scrollHeight > node.clientHeight) ||
        (/auto|scroll/.test(overflowX) && node.scrollWidth > node.clientWidth);
      if (isScroller) box = node.getBoundingClientRect();
    }
    // A bar that a scroll slides off the top comes back with the next one.
    if (box.bottom <= 0) continue;
    if (box.top < -1 || box.bottom > innerHeight + 1 || box.left < -1 || box.right > innerWidth + 1)
      lost.push(
        `${element.tagName.toLowerCase()} "${(element.getAttribute('aria-label') ?? element.textContent ?? '').trim().slice(0, 40)}" ${[box.left, box.top, box.right, box.bottom].map(Math.round).join(',')} of ${innerWidth}x${innerHeight}`,
      );
  }
  return lost;
}

/** Words that run past the pill, control or card they are drawn in, with nothing that clips or scrolls them. */
export function spilledTexts(): string[] {
  const isDrawn = (style: CSSStyleDeclaration) =>
    !/^(transparent|rgba\(0, 0, 0, 0\))$/.test(style.backgroundColor) ||
    ['Top', 'Right', 'Bottom', 'Left'].every(
      (side) => parseFloat(style.getPropertyValue(`border-${side.toLowerCase()}-width`)) > 0,
    );
  const spills: string[] = [];
  for (const element of document.querySelectorAll('body *')) {
    if (element.closest('[inert], svg, script, style') || getComputedStyle(element).visibility === 'hidden') continue;
    const texts = [...element.childNodes].filter((node) => node.nodeType === 3 && node.textContent?.trim());
    if (!texts.length) continue;
    let drawn: Element | null = element;
    for (; drawn && drawn !== document.body; drawn = drawn.parentElement) {
      const style = getComputedStyle(drawn);
      if (style.overflowX !== 'visible' || style.overflowY !== 'visible') drawn = document.body;
      if (drawn === document.body || (style.display !== 'inline' && isDrawn(style))) break;
    }
    if (!drawn || drawn === document.body) continue;
    const box = drawn.getBoundingClientRect();
    const isOut = texts.some((text) => {
      const range = document.createRange();
      range.selectNodeContents(text);
      const lines = [...range.getClientRects()].filter((line) => line.width > 1);
      const isWrapped = lines.some((line) => line.top > lines[0]!.top + line.height / 2);
      return lines.some((line) => {
        // One line may stand taller than its letters; two in a box made for one press against its edges.
        const inset = isWrapped ? 0 : line.height * 0.2;
        return (
          line.left < box.left - 1 ||
          line.right > box.right + 1 ||
          line.top + inset < box.top - 1 ||
          line.bottom - inset > box.bottom + 1
        );
      });
    });
    if (isOut)
      spills.push(
        `${element.tagName.toLowerCase()} "${(element.textContent ?? '').trim().slice(0, 40)}" out of ${drawn.tagName.toLowerCase()} ${(drawn.getAttribute('class') ?? '').slice(0, 90)}`,
      );
  }
  return spills;
}

/** Words broken in the middle, one part on each line, with no hyphen; an address or a code may break anywhere. */
export function brokenWords(): string[] {
  const broken: string[] = [];
  for (const element of document.querySelectorAll('body *')) {
    if (element.closest('[inert], svg, script, style, noscript, pre, code')) continue;
    for (const text of element.childNodes) {
      if (text.nodeType !== 3) continue;
      for (const { 0: word, index } of text.textContent!.matchAll(/[\p{L}'’]{3,}/gu)) {
        // A run of letters longer than any word of the console is a code, not a word.
        if (word.length > 24) continue;
        const range = document.createRange();
        range.setStart(text, index);
        range.setEnd(text, index + word.length);
        const lines = [...range.getClientRects()].filter((line) => line.width > 1);
        if (lines.some((line) => line.top > lines[0]!.top + line.height / 2))
          broken.push(`"${word}" in "${text.textContent!.trim().slice(0, 40)}"`);
      }
    }
  }
  return broken;
}

/** Words that another box is drawn over or right up against, once the page is scrolled to them. */
export function coveredTexts(): string[] {
  const covered: string[] = [];
  const everyHit = document.head.appendChild(document.createElement('style'));
  everyHit.textContent = '* { pointer-events: auto !important; }';
  const scrolled = new Map<Element, readonly [number, number]>();
  /** Whether a box is filled, so it hides what it lies over. */
  const isDrawn = (element: Element) => {
    const { backgroundColor, backgroundImage, opacity } = getComputedStyle(element);
    const alpha = Number(/[,/] ?([\d.]+)\)$/.exec(backgroundColor)?.[1] ?? 1);
    const isFilled = backgroundColor !== 'transparent' && (/^rgb\(/.test(backgroundColor) || alpha > 0.5);
    return Number(opacity) > 0.5 && (isFilled || backgroundImage.includes('url(') || element.matches('img, video'));
  };
  /** Whether a bar that stays put while the page scrolls holds the box: a scroll brings the words out from under it. */
  const staysPut = (element: Element) => {
    for (let node: Element | null = element; node; node = node.parentElement)
      if (/sticky|fixed/.test(getComputedStyle(node).position)) return true;
    return false;
  };
  const layers = '[role=dialog], [role=alertdialog], [role=menu], [role=listbox]';
  const layer = [...document.querySelectorAll(layers)].at(-1);
  for (const element of (layer ?? document.body).querySelectorAll('*')) {
    if (element.closest('[inert], svg, script, style, noscript')) continue;
    const texts = [...element.childNodes].filter((node) => node.nodeType === 3 && node.textContent?.trim());
    if (!texts.length || !element.checkVisibility({ opacityProperty: true, visibilityProperty: true })) continue;
    for (let node = element.parentElement; node; node = node.parentElement)
      if (!scrolled.has(node)) scrolled.set(node, [node.scrollLeft, node.scrollTop]);
    const { top: start, bottom: end } = element.getBoundingClientRect();
    if (start < 0 || end > innerHeight - 64) element.scrollIntoView({ block: 'center', inline: 'nearest' });
    const isBar = !layer && staysPut(element);
    let over: Element | undefined;
    for (const text of texts) {
      const range = document.createRange();
      range.selectNodeContents(text);
      for (const line of range.getClientRects()) {
        let { left, right } = line;
        for (let node: Element | null = element; node && node !== document.body; node = node.parentElement) {
          const { display, overflowX } = getComputedStyle(node);
          if (display === 'inline' || display === 'contents' || overflowX === 'visible') continue;
          const clip = node.getBoundingClientRect();
          [left, right] = [Math.max(left, clip.left), Math.min(right, clip.right)];
        }
        if (right - left < 4) continue;
        const middle = (left + right) / 2;
        const y = (line.top + line.bottom) / 2;
        for (const x of [left - 2, left + 1.5, middle, right - 1.5, right + 2]) {
          const stack = document.elementsFromPoint(x, y);
          const place = stack.indexOf(element);
          const top = (place < 0 ? stack : stack.slice(0, place)).find(isDrawn);
          if (!top || top.contains(element) || element.contains(top)) continue;
          // Beside the words, a box that reaches under their middle too is what they are drawn on.
          const { left: start, right: end } = top.getBoundingClientRect();
          if (place < 0 && start < middle && end > middle) continue;
          // A finger's reach is wider than the box that is drawn.
          if (x < start || x > end) continue;
          if (isBar || layer || !staysPut(top)) over ??= top;
        }
      }
    }
    if (over)
      covered.push(
        `"${element.textContent!.trim().replace(/\s+/g, ' ').slice(0, 40)}" by ${over.tagName.toLowerCase()} "${(over.getAttribute('aria-label') ?? over.textContent ?? '').trim().slice(0, 30)}" ${(over.getAttribute('class') ?? '').slice(0, 80)}`,
      );
  }
  for (const [node, [left, top]] of scrolled) node.scrollTo({ left, top, behavior: 'instant' });
  everyHit.remove();
  return covered;
}

/** Boxes drawn wider than the column they stand in, so they run into its padding or past it. */
export function wideBoxes(): string[] {
  const wide: string[] = [];
  const canvases = [...document.querySelectorAll('#root *')].filter(
    (element) => getComputedStyle(element).touchAction === 'none',
  );
  for (const element of document.querySelectorAll('#root *, [role=dialog] *, [role=menu] *, [role=listbox] *')) {
    const parent = element.parentElement!;
    if (element.closest('[inert], [aria-hidden="true"], svg')) continue;
    const [style, column] = [getComputedStyle(element), getComputedStyle(parent)];
    if (!/static|relative/.test(style.position) || /inline$|contents/.test(style.display)) continue;
    if (column.display === 'contents' || column.display === 'inline' || column.overflowX !== 'visible') continue;
    // What a canvas pans stands where the canvas puts it.
    if (canvases.some((canvas) => canvas.contains(element))) continue;
    const [box, around] = [element.getBoundingClientRect(), parent.getBoundingClientRect()];
    if (box.width <= 1 || parseFloat(style.marginRight) < 0 || parseFloat(style.marginLeft) < 0) continue;
    const edge = around.right - parseFloat(column.paddingRight) - parseFloat(column.borderRightWidth);
    if (box.right > edge + 1.5 && around.width > 1)
      wide.push(
        `${element.tagName.toLowerCase()} "${(element.textContent ?? '').trim().replace(/\s+/g, ' ').slice(0, 40)}" by ${Math.round(box.right - edge)}px · ${(element.getAttribute('class') ?? '').slice(0, 90)}`,
      );
  }
  return wide;
}

/** Pairs of words drawn over each other with nothing opaque between them. */
export function crossedTexts(): string[] {
  interface Line {
    readonly element: Element;
    readonly text: Node;
    readonly at: number;
  }
  /** The middle of a line's letters, as far as the boxes around it show it: tight lines share the edges of theirs. */
  const boxOf = ({ element, text, at }: Line) => {
    const range = document.createRange();
    range.selectNodeContents(text);
    const line = range.getClientRects()[at];
    if (!line) return;
    let { left, right } = line;
    let [top, bottom] = [line.top + line.height / 4, line.bottom - line.height / 4];
    for (let node: Element | null = element; node && node !== document.body; node = node.parentElement) {
      const { display, overflowX, overflowY, opacity, visibility } = getComputedStyle(node);
      if (Number(opacity) < 0.05 || visibility === 'hidden') return;
      if (display === 'inline' || display === 'contents' || (overflowX === 'visible' && overflowY === 'visible'))
        continue;
      const clip = node.getBoundingClientRect();
      // What a scroller hides now can be scrolled into view, so only a box that cuts for good takes from the line.
      if (!/auto|scroll/.test(overflowX)) [left, right] = [Math.max(left, clip.left), Math.min(right, clip.right)];
      if (!/auto|scroll/.test(overflowY)) [top, bottom] = [Math.max(top, clip.top), Math.min(bottom, clip.bottom)];
    }
    return right - left > 1 && bottom - top > 1 ? { left, right, top, bottom } : undefined;
  };
  const lines: { line: Line; box: NonNullable<ReturnType<typeof boxOf>> }[] = [];
  for (const element of document.querySelectorAll('body *')) {
    if (element.closest('[inert], script, style, noscript')) continue;
    for (const text of element.childNodes) {
      if (text.nodeType !== 3 || !text.textContent?.trim()) continue;
      const range = document.createRange();
      range.selectNodeContents(text);
      for (let at = 0; at < range.getClientRects().length; at++) {
        const line = { element, text, at };
        const box = boxOf(line);
        if (box) lines.push({ line, box });
      }
    }
  }
  lines.sort((one, other) => one.box.top - other.box.top);
  type Box = (typeof lines)[number]['box'];
  const crossOf = (one: Box, other: Box) => {
    const [left, right] = [Math.max(one.left, other.left), Math.min(one.right, other.right)];
    const [top, bottom] = [Math.max(one.top, other.top), Math.min(one.bottom, other.bottom)];
    return right - left > 2 && bottom - top > 1 ? { x: (left + right) / 2, y: (top + bottom) / 2 } : undefined;
  };
  const isOpaque = (element: Element) => {
    if (element.matches('img, video, canvas')) return true;
    const { backgroundColor, backgroundImage, opacity } = getComputedStyle(element);
    const alpha = backgroundColor === 'transparent' ? 0 : Number(/[,/] ?([\d.]+)\)$/.exec(backgroundColor)?.[1] ?? 1);
    const isRgb = /^rgb\(/.test(backgroundColor);
    return ((isRgb || alpha > 0.85) && Number(opacity) > 0.9) || backgroundImage.includes('url(');
  };
  const everyHit = document.head.appendChild(document.createElement('style'));
  everyHit.textContent = '* { pointer-events: auto !important; }';
  const scrolled = new Map<Element, readonly [number, number]>();
  const crossed = new Set<string>();
  const wordsOf = ({ text }: Line) => (text.textContent ?? '').trim().replace(/\s+/g, ' ').slice(0, 40);
  for (const [index, first] of lines.entries()) {
    for (let next = index + 1; next < lines.length && lines[next]!.box.top < first.box.bottom; next++) {
      const second = lines[next]!;
      if (first.line.text === second.line.text || !crossOf(first.box, second.box)) continue;
      const { element } = first.line;
      for (let node = element.parentElement; node; node = node.parentElement)
        if (!scrolled.has(node)) scrolled.set(node, [node.scrollLeft, node.scrollTop]);
      element.scrollIntoView({ block: 'center', inline: 'nearest' });
      const [one, other] = [boxOf(first.line), boxOf(second.line)];
      const at = one && other && crossOf(one, other);
      const stack = at ? document.elementsFromPoint(at.x, at.y) : [];
      const places = [stack.indexOf(element), stack.indexOf(second.line.element)].sort((a, b) => a - b);
      const isHidden = places[0]! < 0 || stack.slice(0, places[1]!).some(isOpaque);
      if (!isHidden) crossed.add(`"${wordsOf(first.line)}" and "${wordsOf(second.line)}"`);
      for (const [node, [left, top]] of scrolled) node.scrollTo({ left, top, behavior: 'instant' });
    }
  }
  everyHit.remove();
  return [...crossed];
}

/**
 * How high a finger's reach on a target is, and how far it runs above and below the box, down the target's middle. Only
 * the page's scroller moves: `scrollIntoView` would also scroll a box with hidden overflow and undo a finger's clip.
 */
export function reachDown(element: Element) {
  const scrolls = (box: Element) =>
    box.scrollHeight > box.clientHeight && /(auto|scroll)/.test(getComputedStyle(box).overflowY);
  let region: Element | null = element.parentElement;
  while (region && !scrolls(region)) region = region.parentElement;
  region ??= document.querySelector('main')!;
  const { top: startTop, height: startHeight } = element.getBoundingClientRect();
  region.scrollTop += startTop + startHeight / 2 - (region.getBoundingClientRect().top + region.clientHeight * 0.6);
  const box = element.getBoundingClientRect();
  const x = box.left + Math.min(box.width / 2, 40);
  const owns = (y: number) => element.contains(document.elementFromPoint(x, y));
  const edge = (step: number) => {
    let y = box.top + box.height / 2;
    while (owns(y + step)) y += step;
    return y;
  };
  const [top, bottom] = [edge(-0.25), edge(0.25)];
  return { height: bottom - top, above: box.top - top, below: bottom - box.bottom };
}

/** What hit testing may gain or lose to device pixels at one edge of a reach. */
export const Snap = 0.5;
