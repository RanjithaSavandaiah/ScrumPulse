import angular from 'angular-eslint';
import tseslint from 'typescript-eslint';

/** Real words and coordinates that happen to be short. */
const SHORT_WORDS = ['id', 'x', 'y', 'to', 'by', 'at', 'on', 'is', 'of', 'up', 'AI'];

const ABBREVIATIONS = [
  'acc', 'arr', 'btn', 'cb', 'cfg', 'cnt', 'ctx', 'cur', 'curr', 'desc', 'dev', 'elem', 'err', 'evt', 'fn', 'idx', 'lvl', 'mgr', 'msg', 'num', 'obj', 'opts', 'prev', 'pts', 'rec', 'req', 'res', 'resp', 'str', 'svc', 'tmp', 'usr', 'val'
];

/** id-length and id-denylist do not look into templates. */
const templateNames = {
  meta: { type: 'suggestion', schema: [], messages: { short: 'Name "{{name}}" after what it holds.' } },
  create(context) {
    const check = (node, name) => {
      const isWord = SHORT_WORDS.includes(name) || (name.length > 2 && !ABBREVIATIONS.includes(name));
      if (isWord) return;
      const { start, end } = node.sourceSpan;
      context.report({ loc: { start: { line: start.line + 1, column: start.col }, end: { line: end.line + 1, column: end.col } }, messageId: 'short', data: { name } });
    };
    return {
      ForLoopBlock: node => check(node, node.item.name),
      IfBlockBranch: node => node.expressionAlias && check(node, node.expressionAlias.name),
      LetDeclaration: node => check(node, node.name),
      Reference: node => check(node, node.name)
    };
  }
};

const noRawHtml = {
  meta: { type: 'problem', schema: [], messages: { raw: 'Bind text or components instead of {{name}}, so nothing can inject HTML.' } },
  create: context => ({
    BoundAttribute(node) {
      if (!['innerHTML', 'outerHTML', 'srcdoc'].includes(node.name)) return;
      const { start, end } = node.sourceSpan;
      context.report({ loc: { start: { line: start.line + 1, column: start.col }, end: { line: end.line + 1, column: end.col } }, messageId: 'raw', data: { name: node.name } });
    }
  })
};

export default tseslint.config(
  { ignores: ['dist', 'coverage', '.angular', 'node_modules', 'test-results', 'playwright-report', 'public'] },
  {
    files: ['**/*.ts', 'scripts/**/*.mjs'],
    languageOptions: { parser: tseslint.parser },
    rules: {
      'id-length': ['error', { min: 3, properties: 'never', exceptions: SHORT_WORDS, exceptionPatterns: ['^_'] }],
      'id-denylist': ['error', ...ABBREVIATIONS],
      eqeqeq: ['error', 'always', { null: 'ignore' }],
      'no-eval': 'error',
      'no-implied-eval': 'error',
      'no-new-func': 'error',
      'no-var': 'error',
      'prefer-const': 'error'
    }
  },
  {
    files: ['src/**/*.ts'],
    ignores: ['src/**/*.spec.ts'],
    extends: [tseslint.configs.base, angular.configs.tsRecommended],
    processor: angular.processInlineTemplates,
    rules: {
      '@typescript-eslint/no-explicit-any': 'error',
      '@typescript-eslint/no-non-null-assertion': 'off',
      '@angular-eslint/component-max-inline-declarations': ['error', { template: 120, styles: 60, animations: 0 }],
      '@angular-eslint/no-implicit-take-until-destroyed': 'error',
      '@angular-eslint/no-output-native': 'off',
      '@angular-eslint/no-uncalled-signals': 'off',
      '@angular-eslint/prefer-inject': 'error',
      '@angular-eslint/prefer-output-emitter-ref': 'error',
      '@angular-eslint/prefer-service-decorator': 'error',
      '@angular-eslint/prefer-signal-model': 'error',
      '@angular-eslint/prefer-signals': 'error',
      '@angular-eslint/prefer-standalone': 'error',
      '@angular-eslint/component-selector': ['error', { type: 'element', prefix: 'app', style: 'kebab-case' }],
      'no-restricted-properties': ['error', { property: 'bypassSecurityTrustHtml', message: 'Bind text or components instead, so nothing can inject a script.' }, { property: 'innerHTML', message: 'Bind text or components instead, so nothing can inject a script.' }],
      'no-restricted-imports': ['error', { paths: [
        { name: '@angular/forms', message: 'Use signal forms from @angular/forms/signals.' },
        { name: '@angular/common', importNames: ['CommonModule', 'NgIf', 'NgForOf', 'NgSwitch', 'NgClass', 'NgStyle'], message: 'Use @if, @for, @switch and class or style bindings.' }
      ] }]
    }
  },
  {
    files: ['src/**/*.html'],
    extends: [angular.configs.templateRecommended],
    plugins: { local: { rules: { 'template-names': templateNames, 'no-raw-html': noRawHtml } } },
    rules: {
      'local/template-names': 'error',
      'local/no-raw-html': 'error',
      '@angular-eslint/template/alt-text': 'error',
      '@angular-eslint/template/no-any': 'error',
      '@angular-eslint/template/no-duplicate-attributes': ['error', { ignore: ['class'] }],
      '@angular-eslint/template/no-positive-tabindex': 'error',
      '@angular-eslint/template/prefer-control-flow': 'error',
      '@angular-eslint/template/valid-aria': 'error'
    }
  }
);
