// Opt-in only. The caller supplies an isolated, locally captured registration stack with an approved fixture trial.
import assert from 'node:assert/strict';
import { randomInt } from 'node:crypto';
import { spawn } from 'node:child_process';
import { once } from 'node:events';
import { mkdtempSync, readFileSync, rmSync, statSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { fileURLToPath } from 'node:url';

import { loseCommittedReplies } from './lost-replies.mjs';

const target = process.argv[2];
const interrupt = process.argv.includes('--interrupt');
assert.ok(['android', 'ios'].includes(target), 'Choose android or ios');
assert.ok(process.argv.slice(3).every(option => ['--gst', '--interrupt'].includes(option)));
const gstin = process.argv.includes('--gst') ? sampleRegistration() : undefined;
const root = fileURLToPath(new URL('../', import.meta.url));
const port = Number(process.env.SANKRAV_RETAIL_MERCHANT_API_PORT);
assert.ok(Number.isInteger(port) && port > 1023 && port <= 65535 && port !== 5277, 'Use an isolated stack');
const fileName = process.env.RETAIL_QA_SESSIONS;
assert.ok(fileName?.startsWith('/'), 'Provide the private session fixture path');
const stat = statSync(fileName);
assert.ok(stat.isFile() && (stat.mode & 0o777) === 0o600, 'Use a private fixture');
const { session, recoverySession } = JSON.parse(readFileSync(fileName, 'utf8'));
assert.ok(session?.refreshToken && (!interrupt || recoverySession?.user?.id === session.user?.id));
let phase = 'preflight';

// Same checksum convention as the server's TestTaxProfile.NewGstin. Local manual entry only.
function sampleRegistration() {
  const alphabet = '0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ';
  const letter = () => alphabet[randomInt(10, 36)];
  const digits = String(randomInt(10000)).padStart(4, '0');
  const body = '29' + Array.from({ length: 5 }, letter).join('') + digits + letter() + '1Z';
  let sum = 0;
  for (const [index, value] of Array.from(body).entries()) {
    const product = alphabet.indexOf(value) * (index % 2 + 1);
    sum += Math.floor(product / 36) + product % 36;
  }
  return body + alphabet[(36 - sum % 36) % 36];
}

async function execute(command, args, cwd, env = process.env) {
  const child = spawn(command, args, { cwd, env, stdio: 'inherit' });
  const [status] = await once(child, 'exit');
  assert.equal(status, 0);
}

async function nativeTrial(port) {
  phase = target + ' merchant integration';
  if (target === 'android') {
    await execute('./gradlew', [
      '--no-daemon', '-PmerchantIntegration=true', ':app:testDevelopmentDebugUnitTest', '--rerun',
      '--tests', 'com.sankrav.retail.MerchantIntegrationTest',
    ], join(root, 'android'), {
      ...process.env,
      SANKRAV_ANDROID_QA_SESSION: fileName,
      SANKRAV_ANDROID_QA_PORT: String(port),
      SANKRAV_ANDROID_QA_INTERRUPT: String(interrupt),
      SANKRAV_ANDROID_QA_GSTIN: gstin,
    });
    return;
  }
  const directory = mkdtempSync(join(tmpdir(), 'mobile-check-'));
  try {
    const file = join(directory, 'fixture.json');
    const fixture = { session, recoverySession, gstin, recoverLostResponses: interrupt, origin: 'http://127.0.0.1:' + port + '/api' };
    writeFileSync(file, JSON.stringify(fixture), { mode: 0o600 });
    await execute('./live-check.sh', [file], join(root, 'ios'));
  } finally {
    rmSync(directory, { recursive: true });
  }
}

try {
  if (interrupt) await loseCommittedReplies(port, nativeTrial);
  else await nativeTrial(port);
  console.log('Passed local ' + target + ' onboarding checks.');
} catch {
  console.error('Local ' + target + ' check failed during ' + phase);
  process.exitCode = 1;
}
