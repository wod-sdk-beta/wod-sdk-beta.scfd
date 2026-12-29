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

/** One page at one size: its extents, its device class and every element by its path. */
export interface PageShot {
  deviceClass: string;
  extents: { innerWidth: number; clientWidth: number; scrollWidth: number; mainClient: number; mainScroll: number };
  escapes: string[];
  /** When `main` scrolls sideways: the outermost boxes that reach past its right edge, which name the cause. */
  wide: string[];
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
  return [
    document.querySelectorAll('body *').length,
    document.documentElement.scrollWidth,
    document.documentElement.scrollHeight,
    main?.scrollHeight ?? 0,
    [...document.images].filter(isComing).length +
      document.querySelectorAll('[data-view-loading]').length +
      document.getAnimations().filter((animation) => animation.playState === 'running').length,
  ].join(':');
}

/** Every element's box and visible style, the page extents, and the controls that leave the viewport sideways. */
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
  const Interactive =
    'a[href], button, input:not([type=hidden]), select, textarea, summary, [role=button], [role=tab], [role=link], [role=checkbox], [role=radio], [role=switch], [role=menuitem], [role=option]';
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
    deviceClass: root.dataset.deviceClass ?? '',
    wide,
    extents: {
      innerWidth,
      clientWidth: root.clientWidth,
      scrollWidth: root.scrollWidth,
      mainClient: main?.clientWidth ?? 0,
      mainScroll: main?.scrollWidth ?? 0,
    },
    escapes,
    elements,
  };
}

/** Hit-tests every visible control under touch over its 44px square; `scope`, a selector, limits it to a layer. */
export function auditReach(scope?: string): ReachMiss[] {
  const Interactive =
    'a[href], button, input:not([type=hidden]), select, textarea, summary, [role=button], [role=tab], [role=link], [role=checkbox], [role=radio], [role=switch], [role=menuitem], [role=option], [tabindex]:not([tabindex="-1"])';
  const owner = (node: Element | null) => node?.closest(Interactive) ?? null;
  const owns = (element: Element, hit: Element | null) =>
    !!hit && (hit === element || element.contains(hit) || hit.contains(element));
  const label = (element: Element) =>
    (element.getAttribute('aria-label') ?? element.textContent ?? element.tagName)
      .trim()
      .replace(/\s+/g, ' ')
      .slice(0, 40);
  const scrolled = new Map<Element, [number, number]>();
  const measure = (element: Element) => {
    const rect = element.getBoundingClientRect();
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
    const thieves = new Set<string>();
    for (let i = 0; i < 9; i++) {
      for (let j = 0; j < 9; j++) {
        const hit = owner(
          document.elementFromPoint(
            cx - width / 2 + (width * (i + 0.5)) / 9,
            cy - height / 2 + (height * (j + 0.5)) / 9,
          ),
        );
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
    result = measure(element) ?? result;
    if (!result.pass) misses.push(result.miss);
  }
  for (const [node, [left, top]] of scrolled) {
    node.scrollLeft = left;
    node.scrollTop = top;
  }
  return misses;
}

/**
 * Words and controls that a box with hidden overflow cuts sideways. A trim with an ellipsis or a line clamp is meant,
 * and a box that scrolls brings its content into view, so neither counts; nor does content that is wholly out of view.
 */
export function cutBoxes(): string[] {
  const Interactive = 'a[href], button, input:not([type=hidden]), select, textarea, summary, [role=button], [role=tab]';
  const clipperOf = (element: Element) => {
    for (let node: Element | null = element; node && node !== document.body; node = node.parentElement) {
      const style = getComputedStyle(node);
      if (style.textOverflow === 'ellipsis' || (style.webkitLineClamp && style.webkitLineClamp !== 'none')) return;
      if (/auto|scroll/.test(style.overflowX)) return;
      if (style.overflowX !== 'visible') return node;
    }
    return;
  };
  const cut: string[] = [];
  for (const element of document.querySelectorAll('#root *')) {
    if (element.closest('[inert], [aria-hidden="true"], svg')) continue;
    const texts = [...element.childNodes].filter((node) => node.nodeType === 3 && node.textContent?.trim());
    if (!texts.length && !element.matches(Interactive)) continue;
    if (getComputedStyle(element).visibility === 'hidden') continue;
    const clipper = clipperOf(element);
    if (!clipper) continue;
    const clip = clipper.getBoundingClientRect();
    // A box of 1px or less is text kept for screen readers alone.
    if (clip.width <= 1 || clip.height <= 1) continue;
    const boxes = element.matches(Interactive) && clipper !== element ? [element.getBoundingClientRect()] : [];
    for (const text of texts) {
      const range = document.createRange();
      range.selectNodeContents(text);
      boxes.push(...range.getClientRects());
    }
    const isCut = boxes.some((box) => {
      const isInView = box.right > clip.left && box.left < clip.right;
      return box.width > 1 && isInView && (box.left < clip.left - 1 || box.right > clip.right + 1);
    });
    if (isCut)
      cut.push(
        `${element.tagName.toLowerCase()} "${(element.getAttribute('aria-label') ?? element.textContent ?? '').trim().slice(0, 40)}" in ${clipper.tagName.toLowerCase()} ${(clipper.getAttribute('class') ?? '').slice(0, 90)}`,
      );
  }
  return cut;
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
