import { webRequire } from './web-packages.mjs';

const { ESLint } = webRequire('eslint');
const stylelint = webRequire('stylelint');

export function createEslint(options) {
  return new ESLint({ overrideConfigFile: 'src/frontend/eslint.config.mjs', ...options });
}

export function lintStyles(options) {
  return stylelint.lint({ configFile: 'src/frontend/stylelint.config.mjs', ...options });
}

export async function checkWeb(paths) {
  const eslint = createEslint({ globInputPaths: false, warnIgnored: true });
  const scripts = paths.filter(file => /\.([cm]?ts|html)$/.test(file));
  const styles = paths.filter(file => /\.s?css$/.test(file));
  if (!scripts.length || !styles.length) throw new Error('No frontend sources found.');

  const results = await eslint.lintFiles(scripts);
  const css = await lintStyles({ files: styles, reportNeedlessDisables: true, reportInvalidScopeDisables: true });
  return { css, results, scripts, styles };
}
