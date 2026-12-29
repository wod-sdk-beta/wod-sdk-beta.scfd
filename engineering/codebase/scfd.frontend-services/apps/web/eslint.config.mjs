import js from '@eslint/js';
import vue from 'eslint-plugin-vue';
import globals from 'globals';
import tseslint from 'typescript-eslint';

function disallow(layers) {
  return ['error', { patterns: layers.flatMap((layer) => [`**/${layer}`, `**/${layer}/**`]) }];
}

/** No text of a reader's in a template: it belongs to the language's texts (`texts/texts.md`). */
const noBareStrings = [
  'error',
  {
    allowlist: ['SCFD', 'app', 'api', '(', ')', ',', '.', '·', '—', '–', ':', '/', '%', '+', '…'],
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

export default [
  // `.local/` holds local scratch such as copied vite deps; git ignores it too (root .gitignore).
  { ignores: ['dist/**', 'node_modules/**', 'coverage/**', '.local/**'] },
  js.configs.recommended,
  ...tseslint.configs.recommended,
  ...vue.configs['flat/recommended'],
  {
    files: ['**/*.{ts,vue}'],
    languageOptions: {
      globals: { ...globals.browser, __APP_VERSION__: 'readonly' },
      parserOptions: { parser: tseslint.parser },
    },
    rules: {
      'vue/max-attributes-per-line': 'off',
      'vue/singleline-html-element-content-newline': 'off',
      // Prettier writes void elements self-closed; keep the two formatters in agreement.
      'vue/html-self-closing': ['warn', { html: { void: 'always', normal: 'never', component: 'always' } }],
    },
  },
  { files: ['src/**/*.vue'], rules: { 'vue/no-bare-strings-in-template': noBareStrings } },
  { files: ['*.mjs', 'scripts/**/*.mjs', '*config.ts'], languageOptions: { globals: globals.node } },
  {
    files: ['src/domain/**/*.ts'],
    rules: { 'no-restricted-imports': disallow(['bootstrap', 'application', 'integration', 'presentation']) },
  },
  {
    files: ['src/integration/**/*.ts'],
    rules: { 'no-restricted-imports': disallow(['bootstrap', 'application', 'presentation']) },
  },
  {
    files: ['src/application/**/*.ts'],
    rules: { 'no-restricted-imports': disallow(['bootstrap', 'presentation']) },
  },
  {
    files: ['src/presentation/**/*.{ts,vue}'],
    rules: { 'no-restricted-imports': disallow(['bootstrap', 'integration']) },
  },
  // A page never reaches the HTTP client itself, the package's kit no more than `integration/`.
  {
    files: ['src/presentation/**/pages/**/*.{ts,vue}'],
    rules: { 'no-restricted-imports': disallow(['bootstrap', 'integration', 'fe-scfd/kit']) },
  },
  // Only the router loads a page; `\u002F` is `/`, which a selector's pattern cannot hold.
  {
    files: ['src/**/*.{ts,vue}'],
    ignores: ['src/presentation/**/pages/**', 'src/bootstrap/router/**'],
    rules: {
      'no-restricted-syntax': [
        'error',
        {
          selector:
            ':matches(ImportDeclaration, ImportExpression, ExportNamedDeclaration, ExportAllDeclaration)' +
            '[source.value=/(^|\\u002F)pages\\u002F/]',
          message: 'Only the router loads a page.',
        },
      ],
    },
  },
];
