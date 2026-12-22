import { fileURLToPath } from 'node:url';
import { ignored } from '../../scripts/quality/scope.mjs';

const repository = fileURLToPath(new URL('../../', import.meta.url));

export default {
  ignoreFiles: ignored.map(pattern => repository + pattern),
  overrides: [{ files: ['**/*.scss'], customSyntax: 'postcss-scss' }],
  rules: {
    'block-no-empty': true,
    'color-no-invalid-hex': true,
    'declaration-block-no-duplicate-properties': [true, { ignore: ['consecutive-duplicates-with-different-values'] }],
    'declaration-block-no-duplicate-custom-properties': true,
    'declaration-no-important': true,
    'font-family-no-duplicate-names': true,
    'no-duplicate-selectors': true,
    'no-invalid-position-at-import-rule': true,
    'no-irregular-whitespace': true,
    'selector-max-id': 0,
    'max-nesting-depth': 4,
    'string-no-newline': true,
    'unit-no-unknown': true,
  },
};
