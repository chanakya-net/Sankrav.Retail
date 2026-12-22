import { createRequire } from 'node:module';

// The Bun workspace in src/frontend installs every npm package these scripts use.
export const webRequire = createRequire(new URL('../../src/frontend/package.json', import.meta.url));
