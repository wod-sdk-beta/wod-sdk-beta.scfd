/**
 * The functions the key-route suite runs inside the page. Each is self-contained: Playwright sends its source to the
 * page, so none may use anything outside its own body.
 */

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
}

/**
 * Test-only CSS for every run: no scroller draws a scrollbar. Its thickness follows the OS setting (classic or
 * overlay), not the input: desktop WebKit reserves 10px where touch WebKit reserves none, and a flex line that once
 * held a classic bar kept its 10px in one run only. With no bar anywhere, a box differs only by our rules or by the
 * browser's input behaviour. A constructed sheet applies before the first layout, so no run lays out twice.
 * Sideways overflow is still read from `scrollWidth`, which no scrollbar style changes.
 */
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
    // After a rewrite, lay \`main\` out from scratch. WebKit keeps the scrollable overflow it computed under the old
    // media: \`main\` went on scrolling sideways (498 > 365 at 375 on Activity), though a fresh layout of the same styles
    // does not. Only \`main\`: a whole-page relayout also dropped the sideways filter row's 10px scrollbar, which the
    // \`touch\` run (real touch media) keeps, and moved 958 boxes on /sources. No device rewrites its media after load.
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

/** A cheap fingerprint of the layout, read until two in a row agree. */
export function layoutSignature(): string {
  const main = document.querySelector('main');
  return [
    document.querySelectorAll('body *').length,
    document.documentElement.scrollWidth,
    document.documentElement.scrollHeight,
    main?.scrollHeight ?? 0,
    [...document.images].filter((image) => !image.complete).length,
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
  // A body child is keyed by what it is, not where it sits: portal layers (the `z-modal` layer, live regions) are
  // added to the body when first used, so their order differs between runs. Below the body the index is stable.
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
  // A box clipped to 1px or less draws nothing (sr-only text, live regions), nor does anything inside it, so its styles
  // cannot show and are not compared. WebKit left the live regions' inherited color stale in one run only. An element
  // that is clipped in one run and drawn in the other still differs: it is only in one shot.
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

/**
 * Hit-tests every visible control under touch: 81 points over the 44px square centred on it (its box where larger).
 * A control passes when every point lands on it, or, in a dense row, on a neighbouring control while the central 24px
 * square stays its own (WCAG 2.5.8 spacing). Points that land on nothing are the miss.
 *
 * A control that misses at the page's resting scroll is scrolled to the middle of its scrollers and tested again, as a
 * person scrolls before tapping: at rest the frame's bars (top bar, bottom bar) may cover part of a control below the
 * fold. Every scroller is put back afterwards, so the next load starts from the same place in every run. `scope`, a
 * selector, limits the audit to the controls inside an open layer, such as a drawer above an inert page.
 */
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
    // Likewise at an edge of a region that scrolls on past it (the page's scroll region above a bottom bar): a scroll
    // brings the control into the open, so its reach is not measured against what lies past that edge.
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
    for (let i = 0; i < 5; i++) {
      for (let j = 0; j < 5; j++) {
        if (owns(element, owner(document.elementFromPoint(cx - 12 + 2.4 + i * 4.8, cy - 12 + 2.4 + j * 4.8)))) core++;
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
