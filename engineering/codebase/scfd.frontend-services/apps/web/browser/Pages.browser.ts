import { expect } from '@playwright/test';
import { ConsolePages } from './ConsolePages';
import { Desktop, sizeOf, test } from './OpenTab';
import { openWatchedTab, problemsOf } from './PageProblems';
import { load, settle } from './Settle';

/** Every page of the router at a phone, a tablet and a desktop width, with the checks that hold for any page. */

const Sizes = [sizeOf(320), [768, 1024], Desktop] as const;

for (const [name, path] of Object.entries(ConsolePages))
  test(`page ${name}: nothing sideways, cut, overlapping or unnamed, and no error`, async ({ browser }) => {
    const failures: string[] = [];
    await Promise.all(
      Sizes.map(async (size) => {
        const page = await openWatchedTab(browser, size, failures, {});
        await load(page, path, size);
        await settle(page, false);
        await expect(page.locator('main h1, main h2').first()).toBeVisible();
        for (const problem of await problemsOf(page)) failures.push(`@${size[0]} ${problem}`);
        await page.context().close();
      }),
    );
    expect(failures.sort(), failures.join('\n')).toEqual([]);
  });

/** One part a page of each kind of problem, by the words `problemsOf` starts its line with. */
const Faults = {
  'cut: div': '<div style="width: 60px; overflow: hidden; white-space: nowrap">Words cut at the side</div>',
  'cut: a':
    '<a href="#" style="display: flex; width: 60px; overflow: hidden; text-overflow: ellipsis; white-space: nowrap">Cut with no dots</a>',
  'cut: in height': '<div style="height: 26px; overflow: hidden; line-height: 20px">One line<br />and another</div>',
  'cut: placeholder':
    '<input aria-label="Field" placeholder="A placeholder longer than its field" style="width: 80px; height: 44px" />',
  spills: '<div style="width: 60px; border: 1px solid; white-space: nowrap">Words past their box</div>',
  'spills: b':
    '<b style="display: block; width: 60px; height: 22px; border: 1px solid; font-size: 12px; line-height: 12px">Words on two lines</b>',
  'wider than its column': '<div style="width: 60px"><div style="width: 90px; height: 20px"></div></div>',
  'broken word': '<div style="width: 40px; overflow-wrap: anywhere">Publications</div>',
  covered:
    '<div style="position: relative"><span>Words under a box</span><b style="position: absolute; inset: 0 auto 0 0; width: 40px; background: #ddd"></b></div>',
  'text over text':
    '<div style="position: relative"><span>Words below</span><b style="position: absolute; inset: 0">Words above</b></div>',
  'out of reach':
    '<div style="position: fixed; top: 0; right: 0; width: 90px"><button style="position: absolute; top: 90vh; height: 200px">Low</button></div>',
  'button without a name': '<button style="width: 44px; height: 44px"></button>',
  overlap:
    '<button style="width: 44px; height: 44px">One</button><button style="width: 44px; height: 44px; margin-left: -16px">Two</button>',
  reach: '<button style="width: 24px; height: 24px; padding: 0">x</button>',
} as const;

/** What looks like a fault and is none: a trim with dots, a list that scrolls, words on their own ground. */
const Sound =
  '<div style="width: 60px; overflow: hidden; white-space: nowrap; text-overflow: ellipsis">Trimmed with dots</div>' +
  '<div style="width: 60px; overflow-x: auto; white-space: nowrap">Scrolls to its end</div>' +
  '<div style="position: relative; background: #ddd">Words on their own ground</div>' +
  '<button style="width: 44px; height: 44px">Yes</button>';

test('problems: each kind is found on a page made of it, and none on a sound page', async ({ browser }) => {
  const page = await openWatchedTab(browser, sizeOf(375), [], {});
  const problemsWith = async (part: string) => {
    await page.setContent(
      `<meta name="viewport" content="width=device-width"><div id="root"><main style="padding: 60px">${part}</main></div>`,
    );
    return problemsOf(page);
  };
  for (const [kind, part] of Object.entries(Faults))
    expect(
      (await problemsWith(part)).map((problem) => problem.slice(0, kind.length)),
      kind,
    ).toContain(kind);
  expect(await problemsWith(Sound)).toEqual([]);
});
