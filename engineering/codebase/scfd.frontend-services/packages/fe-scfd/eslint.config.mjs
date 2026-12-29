import { readdirSync, readFileSync } from 'node:fs';
import js from '@eslint/js';
import vue from 'eslint-plugin-vue';
import globals from 'globals';
import tseslint from 'typescript-eslint';

/** No text of a reader's in a template: it belongs to the language's texts (`texts/texts.md`). */
const noBareStrings = [
  'error',
  {
    allowlist: ['SCFD', 'hv_…', '(', ')', ',', '.', '·', '—', '–', ':', '/', '%', '+', '…'],
    attributes: {
      '/.+/': [
        'title',
        'aria-label',
        'aria-description',
        'aria-placeholder',
        'aria-roledescription',
        'aria-valuetext',
        'alt',
        'label',
        'placeholder',
        'content',
        'what',
        'heading',
        'description',
      ],
    },
    directives: ['v-text'],
  },
];

const consoleFolder = 'src/admin/scfdConsole/';

/** The components whose texts have moved: those that read `consoleTexts`. Once all do, this becomes `src/**`. */
const translated = readdirSync(new URL(consoleFolder, import.meta.url))
  .filter((name) => name.endsWith('.vue'))
  .map((name) => consoleFolder + name)
  .filter((path) => readFileSync(new URL(path, import.meta.url), 'utf8').includes('consoleTexts'));

export default [
  { ignores: ['dist/**', 'node_modules/**', 'coverage/**'] },
  js.configs.recommended,
  ...tseslint.configs.recommended,
  ...vue.configs['flat/recommended'],
  {
    files: ['**/*.{ts,vue}'],
    languageOptions: { globals: globals.browser, parserOptions: { parser: tseslint.parser } },
    rules: {
      'vue/max-attributes-per-line': 'off',
      'vue/singleline-html-element-content-newline': 'off',
      // Prettier writes void elements self-closed; keep the two formatters in agreement.
      'vue/html-self-closing': ['warn', { html: { void: 'always', normal: 'never', component: 'always' } }],
    },
  },
  { files: translated, rules: { 'vue/no-bare-strings-in-template': noBareStrings } },
  { files: ['*.mjs', 'scripts/**/*.mjs', '*config.ts'], languageOptions: { globals: globals.node } },
];
