import { expect, test } from 'bun:test';
import { existsSync, readFileSync, realpathSync } from 'node:fs';
import { createRequire } from 'node:module';
import { join, sep } from 'node:path';
import ts from 'typescript';
import { fileURLToPath } from 'node:url';

const root = fileURLToPath(new URL('../../../../../', import.meta.url));
const members = [
  'src/frontend/sankrav-retail',
  'src/frontend/shared/ui',
  'src/frontend/shared/api',
];
const manifest = (directory: string) => join(root, directory, 'package.json');

test('Retail and its shared packages resolve one installed Angular core', () => {
  expect(existsSync(manifest('src/frontend'))).toBe(true);
  expect(existsSync(join(root, 'src/frontend/bun.lock'))).toBe(true);
  expect(existsSync(join(root, 'src/frontend/sankrav-retail/bun.lock'))).toBe(false);

  const packages = members.map((member) =>
    realpathSync(createRequire(manifest(member)).resolve('@angular/core/package.json')),
  );
  expect(new Set(packages).size).toBe(1);
  expect(JSON.parse(readFileSync(packages[0], 'utf8')).version).toBe('22.3.0');
});

test('shared code have no dependencies on merchant applications or POS libraries', async () => {
  const merchantApp = join(root, 'src/frontend/sankrav-retail') + sep;
  const merchantOnly = /^(?:sankrav\.retail(?:\/|$)|@angular\/service-worker(?:\/|$)|@ngrx\/|@zxing\/)/;
  const signalR = /^@microsoft\/signalr(?:\/|$)/;
  const compilerOptions: ts.CompilerOptions = { moduleResolution: ts.ModuleResolutionKind.Bundler };

  for (const member of members.slice(1)) {
    const directory = join(root, member);
    const shared = member.startsWith('src/frontend/shared/');
    const forbidden = (name: string) => merchantOnly.test(name) || (shared && signalR.test(name));
    const app = JSON.parse(readFileSync(manifest(member), 'utf8'));
    const dependencies = Object.keys({
      ...app.dependencies,
      ...app.devDependencies,
      ...app.peerDependencies,
    });
    expect(dependencies.filter(forbidden)).toEqual([]);

    for await (const file of new Bun.Glob('src/**/*.ts').scan({ cwd: directory, absolute: true })) {
      const { importedFiles } = ts.preProcessFile(readFileSync(file, 'utf8'), true);
      for (const { fileName } of importedFiles) {
        expect(forbidden(fileName), fileName).toBe(false);
        const path = ts.resolveModuleName(fileName, file, compilerOptions, ts.sys).resolvedModule
          ?.resolvedFileName;
        if (!path) continue;
        expect(path.startsWith(merchantApp), file).toBe(false);
        if (shared) {
          expect(path.startsWith(join(root, 'src/frontend/licensing') + sep), file).toBe(false);
        }
      }
    }
  }
});

test('shared peer ranges are satisfied by the versions the apps use', () => {
  for (const member of members.slice(1)) {
    const { peerDependencies } = JSON.parse(readFileSync(manifest(member), 'utf8'));
    for (const [name, range] of Object.entries<string>(peerDependencies)) {
      const resolve = (directory: string) =>
        createRequire(manifest(directory)).resolve(`${name}/package.json`);
      const installed = realpathSync(resolve(member));
      const { version } = JSON.parse(readFileSync(installed, 'utf8'));
      expect(Bun.semver.satisfies(version, range), name).toBe(true);
      expect(realpathSync(resolve(members[0]))).toBe(installed);
    }
  }
});
