// Opt-in only. The caller supplies an isolated, locally captured registration stack with an approved fixture trial.
import assert from 'node:assert/strict';
import { randomBytes, randomInt, randomUUID } from 'node:crypto';
import { spawn } from 'node:child_process';
import { once } from 'node:events';
import { mkdtempSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { chromium } from '@playwright/test';

import { loseCommittedReplies } from './lost-replies.mjs';

const target = process.argv[2];
const interrupt = process.argv.includes('--interrupt');
assert.ok(['android', 'ios', 'browser'].includes(target), 'Choose android, ios or browser');
assert.ok(process.argv.slice(3).every(option => ['--gst', '--interrupt'].includes(option)));
assert.ok(target !== 'browser' || process.argv.length === 3);
const gstin = process.argv.includes('--gst') ? sampleRegistration() : undefined;
const root = fileURLToPath(new URL('../', import.meta.url));
const ports = ['MERCHANT_API', 'WEB', 'MAILPIT_UI'].map(name => Number(process.env['INTELIBILL_' + name + '_PORT']));
assert.ok(ports.every(port => Number.isInteger(port) && port > 1023 && port <= 65535), 'Explicit local ports required');
assert.ok(!ports.some(port => [4000, 5277, 8025].includes(port)), 'Use an isolated stack');
const [api, web, mail] = ports.map(port => 'http://localhost:' + port);
const identifier = 'mobile-' + randomUUID() + '@example.test';
const password = () => 'Mm1!' + randomBytes(24).toString('hex');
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

async function post(path, body) {
  return fetch(api + '/api/auth/' + path, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify(body),
    redirect: 'error',
  });
}

async function mailLink(path) {
  const end = Date.now() + 30000;
  while (Date.now() < end) {
    const result = await fetch(mail + '/api/v1/messages', { redirect: 'error' });
    const { messages } = await result.json();
    for (const message of messages) {
      if (message.To?.[0]?.Address !== identifier) continue;
      const response = await fetch(mail + '/api/v1/message/' + encodeURIComponent(message.ID), { redirect: 'error' });
      const { Text } = await response.json();
      const link = Text.split(/\s+/).find(value => value.startsWith(web + path));
      if (link && new URL(link).origin === web && new URL(link).pathname === path) return link;
    }
    await new Promise(resolve => setTimeout(resolve, 500));
  }
  throw Error('No captured mail');
}

async function submit(page, path) {
  const [reply] = await Promise.all([
    page.waitForResponse(r => r.url() === web + '/api/auth/' + path && r.request().method() === 'POST'),
    page.locator('button[type=submit]').click(),
  ]);
  return reply.status();
}

async function verifiedAccount(browser) {
  phase = 'email registration';
  const first = password();
  const response = await post('enrollment/email/request', { email: identifier });
  assert.equal(response.status, 202);
  const enrollment = await mailLink('/auth/verify-email');
  phase = 'browser completion';
  const page = await browser.newPage();
  await page.goto(enrollment);
  await page.fill('#first-name', 'Sample');
  await page.fill('#last-name', 'Merchant');
  await page.fill('#chosen-password', first);
  await page.fill('#confirm-password', first);
  assert.equal(await submit(page, 'enrollment/email/confirm'), 200);
  await page.close();

  phase = 'request password reset';
  const reset = await post('password-reset/request', { email: identifier });
  assert.ok(reset.ok);
  const link = await mailLink('/reset-password');
  const next = password();
  phase = 'cancel browser handoff';
  const cancelled = await browser.newPage();
  await cancelled.goto(link);
  await cancelled.close();
  phase = 'complete password reset on another device';
  const second = await browser.newPage();
  await second.goto(link);
  await second.fill('#password', next);
  await second.fill('#confirmPassword', next);
  assert.equal(await submit(second, 'password-reset/confirm'), 200);
  await second.close();
  phase = 'refuse a consumed reset link';
  const replay = await post('password-reset/confirm', {
    email: identifier, token: new URL(link).searchParams.get('token'), newPassword: password(),
  });
  assert.ok([400, 401].includes(replay.status));
  assert.equal((await post('login', { identifier, password: first })).status, 401);
  return next;
}

async function requestDeletion(browser, password) {
  phase = 'public deletion route';
  const page = await browser.newPage({ viewport: { width: 390, height: 844 } });
  const path = web + '/account-deletion';
  const requests = web + '/api/auth/account-deletion-requests';
  let submitted = 0;
  page.on('request', request => {
    if (request.url() === requests && request.method() === 'POST') submitted++;
  });
  await page.goto(web + '/login');
  await page.locator('[href="/account-deletion"]').click();
  await page.waitForURL(path);
  // The router changes the address before login has completed its availability read.
  // Wait for the actual form before filling it, then submit only after Angular validates.
  const ready = page.waitForResponse(response =>
    response.request().method() === 'GET' && response.url() === web + '/api/auth/phone/availability');
  await page.locator('[href="/login"]').click();
  await page.waitForURL(web + '/login');
  await ready;
  phase = 'sign in for deletion';
  await page.fill('#identifier', identifier);
  await page.fill('#password', password);
  await page.locator('form.ng-valid button[type=submit]:enabled').waitFor();
  phase = 'submit login for deletion';
  assert.equal(await submit(page, 'login'), 200);
  phase = 'return after sign-in';
  await page.waitForURL(path);
  phase = 'explicit confirmation without a shop';
  const next = page.getByRole('button', { name: 'Continue' });
  await next.click();
  await page.getByRole('button', { name: 'Cancel' }).click();
  assert.equal(submitted, 0);
  await next.click();
  phase = 'submit deletion';
  const [reply] = await Promise.all([
    page.waitForResponse(response => response.url() === requests),
    page.getByRole('button', { name: 'Request account deletion' }).click(),
  ]);
  assert.equal(reply.status(), 202);
  assert.equal(submitted, 1);
  await page.getByRole('status').filter({ hasText: 'received' }).waitFor();
}

async function execute(command, args, cwd, env = process.env) {
  const child = spawn(command, args, { cwd, env, stdio: 'inherit' });
  const [status] = await once(child, 'exit');
  assert.equal(status, 0);
}

async function nativeTrial(password, port) {
  phase = target + ' merchant integration';
  if (target === 'android') {
    await execute('./gradlew', [
      '--no-daemon', '-PmerchantIntegration=true', ':app:testDevelopmentDebugUnitTest', '--rerun',
      '--tests', 'com.sankrav.retail.MerchantIntegrationTest',
    ], join(root, 'android'), {
      ...process.env,
      SANKRAV_ANDROID_QA_EMAIL: identifier,
      SANKRAV_ANDROID_QA_PASSWORD: password,
      SANKRAV_ANDROID_QA_PORT: String(port),
      SANKRAV_ANDROID_QA_INTERRUPT: String(interrupt),
      SANKRAV_ANDROID_QA_GSTIN: gstin,
    });
    return;
  }
  const directory = mkdtempSync(join(tmpdir(), 'mobile-check-'));
  try {
    const file = join(directory, 'fixture.json');
    const fixture = { identifier, password, gstin, recoverLostResponses: interrupt, origin: 'http://127.0.0.1:' + port + '/api' };
    writeFileSync(file, JSON.stringify(fixture), { mode: 0o600 });
    await execute('./live-check.sh', [file], join(root, 'ios'));
  } finally {
    rmSync(directory, { recursive: true });
  }
}

async function verifySavedShop(password) {
  phase = 'verify saved shop and confirmed trial with an independent sign-in';
  const response = await post('login', { identifier, password });
  assert.equal(response.status, 200);
  const { shops, accessToken, refreshToken } = await response.json();
  try {
    assert.equal(shops.length, 1);
    const shop = shops[0].shopId;
    assert.match(shop, /^[0-9a-f-]{36}$/i);
    const get = async path => {
      const result = await fetch(api + '/api/' + path, {
        headers: { Authorization: 'Bearer ' + accessToken },
        redirect: 'error',
      });
      assert.equal(result.status, 200);
      return result.json();
    };
    const saved = await get('shops/' + shop);
    assert.equal(saved.gstNumber ?? null, gstin ?? null);
    assert.equal(saved.taxProfile.taxRegime, gstin ? 'Regular' : 'Unregistered');
    const status = await get('licensing/shops/' + shop + '/status');
    assert.equal(status.shopId, shop);
    assert.equal(status.state, 'Active');
    assert.equal(status.term.basis, 'Trial');
    assert.equal(status.entitlementSynchronization, 'Applied');
  } finally {
    assert.ok((await post('token/revoke', { refreshToken })).ok);
  }
}

const browser = await chromium.launch();
try {
  const secret = await verifiedAccount(browser);
  if (target === 'browser') await requestDeletion(browser, secret);
  else if (interrupt) await loseCommittedReplies(ports[0], port => nativeTrial(secret, port));
  else await nativeTrial(secret, ports[0]);
  if (target !== 'browser') await verifySavedShop(secret);
  console.log('Passed local registration, recovery and ' + target + ' checks.');
} catch {
  // Never print Playwright errors here. They may contain the one-time URL.
  console.error('Local ' + target + ' check failed during ' + phase);
  process.exitCode = 1;
} finally {
  await browser.close();
}
