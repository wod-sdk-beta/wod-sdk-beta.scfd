/** The words a screen reader reads in `element`: its text without what `aria-hidden` takes from it, single-spaced. */
export function spokenText(element: Element): string {
  if (element.getAttribute('aria-hidden') === 'true') return '';
  const heard = element.cloneNode(true) as Element;
  for (const hidden of heard.querySelectorAll('[aria-hidden="true"]')) hidden.remove();
  return (heard.textContent ?? '').replace(/\s+/g, ' ').trim();
}
