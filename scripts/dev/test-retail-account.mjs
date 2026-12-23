// Disposable local Identity + Retail stacks only. No traces, URLs, sessions or mail contents in output.
import {
  createHash,
  createHmac,
  randomUUID,
  X509Certificate,
} from "node:crypto";
import { readFileSync } from "node:fs";
import { strict as assert } from "node:assert";
import { webRequire } from "../quality/web-packages.mjs";

const { chromium } = webRequire("@playwright/test");

const origin = "https://retail.sankrav.test";
const account = "accounts.sankrav.test";
const {
  RETAIL_HTTPS_PORT = "443",
  IDENTITY_HTTPS_PORT = "28443",
  IDENTITY_MAIL_PORT = "28125",
  IDENTITY_CERT_FILE,
  RETAIL_IDENTITY_DIR,
} = process.env;
assert(RETAIL_IDENTITY_DIR && IDENTITY_CERT_FILE);
const pins = [
  RETAIL_IDENTITY_DIR + "/retail.sankrav.test.pem",
  IDENTITY_CERT_FILE,
].map((file) => {
  const certificate = new X509Certificate(readFileSync(file));
  const key = certificate.publicKey.export({ type: "spki", format: "der" });
  return createHash("sha256").update(key).digest("base64");
});
for (const port of [RETAIL_HTTPS_PORT, IDENTITY_HTTPS_PORT, IDENTITY_MAIL_PORT])
  assert(/^\d{1,5}$/.test(port));
const context = await chromium.launchPersistentContext("", {
  channel: "chromium",
  viewport: null,
  locale: "en-IN",
  args: [
    "--ignore-certificate-errors-spki-list=" + pins.join(","),
    "--host-resolver-rules=MAP retail.sankrav.test 127.0.0.1:" +
      RETAIL_HTTPS_PORT +
      ", MAP " +
      account +
      ":8443 127.0.0.1:" +
      IDENTITY_HTTPS_PORT,
  ],
});

context.setDefaultTimeout(22_000);
const page = context.pages()[0];
const email = "browser-" + randomUUID() + "@sankrav.test";
const responses = [];
const password = "Test-" + randomUUID() + "-A8!";
let phase = "sign-in";

async function messageText(address) {
  const api = "http://127.0.0.1:" + IDENTITY_MAIL_PORT + "/api/v1/";
  for (let i = 0; i < 30; i++) {
    const mail = await (await fetch(api + "messages")).json();
    const message = mail.messages.find((m) =>
      m.To.some((r) => r.Address === address),
    );
    if (message) {
      const contents = await (
        await fetch(api + "message/" + message.ID)
      ).json();
      return contents.Text;
    }
    await new Promise((resolve) => setTimeout(resolve, 1000));
  }
  throw new Error("Mail unavailable");
}

function authenticatorCode(key) {
  const bits = key
    .replaceAll(/[^A-Z2-7]/g, "")
    .split("")
    .map((c) =>
      "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567"
        .indexOf(c)
        .toString(2)
        .padStart(5, "0"),
    )
    .join("");
  const bytes = Buffer.from(
    bits.match(/.{8}/g).map((byte) => parseInt(byte, 2)),
  );
  const step = Buffer.alloc(8);
  step.writeBigUInt64BE(BigInt(Math.floor(Date.now() / 30_000)));
  const digest = createHmac("sha1", bytes).update(step).digest();
  const value = digest.readUInt32BE(digest.at(-1) & 15) & 0x7fffffff;
  return String(value % 1000000).padStart(6, "0");
}

function watch(target) {
  target.on("response", (response) => {
    const { pathname } = new URL(response.url());
    if (
      response.request().isNavigationRequest() &&
      /^\/(Account|connect)\/[A-Za-z]+$/.test(pathname)
    ) {
      responses.push([pathname, response.status()]);
    }
    if (pathname.startsWith("/api/identity/"))
      responses.push([pathname.split("/").at(-1), response.status()]);
  });
}

async function admitted(target) {
  // Read the disposable profile after navigation. A reload can discard the response
  // body before a Playwright response listener has finished decoding it.
  const key = "inventory.auth.session.local";
  await target.waitForFunction(
    ({ origin, key }) => location.origin === origin && !!localStorage.getItem(key),
    { origin, key },
  );
  return target.evaluate((key) => JSON.parse(localStorage.getItem(key)), key);
}

async function resume(target) {
  const proceed = target
    .locator('form[action*="Continue"] button[type=submit]')
    .first();
  await proceed
    .or(target.locator("#mfa-first-code"))
    .or(target.locator("app-root"))
    .first()
    .waitFor();
  if (await proceed.isVisible()) await proceed.click();
}

async function enroll(target) {
  const key = await target.locator("[data-mfa-key]").innerText();
  await target.locator("#mfa-first-code").fill(authenticatorCode(key));
  await target.locator("form:has(#mfa-first-code) button[type=submit]").click();
  await target.locator("[data-recovery-codes]").waitFor();
  return key;
}

async function appSession(channel) {
  phase = channel + " browser hand-off";
  const app = await context.newPage();
  watch(app);
  const verifier =
    randomUUID().replaceAll("-", "") +
    randomUUID().replaceAll("-", "").slice(0, 11);
  const installationId = randomUUID();
  const challenge = createHash("sha256").update(verifier).digest("base64url");
  const post = (path, body) =>
    page.evaluate(
      async ({ path, body }) =>
        (
          await fetch("/api/identity/app/" + path, {
            method: "POST",
            headers: { "content-type": "application/json" },
            body: JSON.stringify(body),
          })
        ).json(),
      { path, body },
    );
  const { attempt, signInUrl } = await post("start", {
    channel,
    challenge,
    installationId,
    requireMfa: false,
    forceFresh: false,
  });
  assert.equal(new URL(signInUrl).origin, origin);
  await app.goto(signInUrl);
  // An existing central session can redirect through the issuer without rendering a page.
  await app.waitForURL((url) =>
    url.hostname === account || (url.origin === origin && url.pathname === "/login")
  );
  if (new URL(app.url()).pathname === "/Account/ContinueAs") await resume(app);
  phase = channel + " verified return";
  const href = await app
    .locator('a[href*="/app-return/"]')
    .getAttribute("href");
  const url = new URL(href);
  assert.equal(url.origin + url.pathname, origin + "/app-return/" + channel);
  const data = {
    attempt,
    installationId,
    verifier,
    returnCode: url.hash.slice(1),
  };
  const result = await post("complete", data);
  assert.equal(result.outcome, "signed-in");
  assert.equal((await post("complete", data)).outcome, "restart");
  await app.close();
  return result.session;
}

async function call(path, token, body) {
  return page.evaluate(
    async ({ path, token, body }) => {
      const response = await fetch("/api/" + path, {
        method: "POST",
        headers: {
          "Content-Type": "application/json",
          Authorization: "Bearer " + token,
        },
        body: JSON.stringify(body),
      });
      return {
        status: response.status,
        data: await response.json().catch(() => null),
      };
    },
    { path, token, body },
  );
}

async function checkReturningUser() {
  phase = "returning user without a shop";
  const returning = await context.browser().newContext();
  try {
    const other = await returning.newPage();
    other.setDefaultTimeout(22_000);
    let logins = 0;
    other.on("response", response => {
      if (response.status() === 200 && new URL(response.url()).pathname === "/Account/SignIn") logins++;
    });
    await other.goto(origin + "/");
    await other.locator("#signin-identifier").fill(email);
    await other.locator("#signin-password").fill(password);
    await other.locator("form.auth-form:has(#signin-password) button[type=submit]").click();
    await other.locator("#mfa-first-code").waitFor();
    phase = "cancel setup and retry";
    await other.locator("[data-cancel-link]").click();
    await other.locator('[role="alert"]').waitFor();
    assert.equal(new URL(other.url()).origin, origin);
    assert.equal(await other.evaluate(() => localStorage.getItem("inventory.auth.session.local")), null);
    await other.getByRole("button", { name: "Continue with Sankrav Account" }).click();
    await other.locator("#mfa-first-code").waitFor();
    assert.equal(logins, 1);
  } finally {
    await returning.close();
  }
}

async function verifyOwner() {
  phase = "direct owner setup after email confirmation";
  await page.locator("#mfa-first-code").waitFor();
  assert.equal(responses.filter(([path]) => path === "/Account/SignIn").length, 1);
  if (process.env.RETAIL_TEST_LEGACY_SESSION !== "1") await checkReturningUser();
  phase = "owner enrollment";
  const key = await enroll(page);
  await page.locator("#sign-in-after-setup").waitFor();
  phase = "fresh owner sign-in after saving recovery codes";
  await page.locator("#continue-product").click();
  await page.locator("#signin-identifier").fill(email);
  await page.locator("#signin-password").fill(password);
  await page.locator("form.auth-form:has(#signin-password) button[type=submit]").click();
  await page.locator("#mfa-totp-code").waitFor();
  // The authenticator code used during setup cannot also be used for sign-in.
  await page.waitForTimeout(31_000 - (Date.now() % 30_000));
  await page.locator("#mfa-totp-code").fill(authenticatorCode(key));
  await page.locator("form:has(#mfa-totp-code) button[type=submit]").click();
}

async function createFirstShop() {
  const legacy = process.env.RETAIL_TEST_LEGACY_SESSION === "1";
  const beforeVerification = legacy ? 1 : 0;
  const firstSession = page.waitForResponse(r => r.url() === origin + "/api/identity/complete");
  const posts = [];
  const results = [];
  page.on("response", response => {
    if (response.url() === origin + "/api/shops" && response.request().method() === "POST") {
      results.push(response.status());
    }
  });
  const starts = [];
  page.on("request", request => {
    if (request.method() !== "POST") return;
    if (request.url() === origin + "/api/shops") posts.push(request.postDataJSON());
    if (request.url() === origin + "/api/identity/start") {
      const { requireMfa, forceFresh } = request.postDataJSON();
      starts.push({ requireMfa, forceFresh });
    }
  });
  await page.locator("#confirmation button[type=submit]").click();
  assert.equal((await firstSession).status(), 200);
  // A top-level redirect may discard the initial response before Playwright can read it.
  // Check the session actually installed by the browser and the registered email on return.
  if (legacy) {
    const prior = await admitted(page);
    assert.equal(prior.user.email, email);
    assert.equal(prior.activeShopId, null);
    assert.equal(prior.ownerVerified, undefined);
  } else {
    await verifyOwner();
    await page.getByTestId("create-gst-unregistered").waitFor();
    const verified = await admitted(page);
    assert.equal(verified.user.email, email);
    assert.equal(verified.ownerVerified, true);
    assert.equal(verified.activeShopId, null);
    assert.equal(posts.length, 0);
  }
  phase = "first shop form";
  await page.getByTestId("create-gst-unregistered").check();
  await page.getByTestId("create-gst-continue").click();
  await page.locator("#shop-name").fill("Account smoke");
  await page.locator("#shop-address").fill("42 Ring Road");
  await page.locator("#shop-city").fill("Bengaluru");
  await page.locator("#shop-state").fill("KA");
  await page.locator("#shop-pincode").fill("560001");
  await page.getByTestId("create-continue-tax").click();
  await page.locator("#create-shop-state-code").selectOption("29");
  await page.locator('[data-regime="Unregistered"]').click();
  await page.getByTestId("create-continue-invoice").click();
  await page.locator("#invoice-footer-note").fill("Thank you from Account smoke");
  const submit = page.locator('button[form="create-shop-form"]');
  assert.equal((await submit.innerText()).trim(), "Create Shop");
  if (legacy) {
    await submit.click();
    await page.locator("#mfa-first-code").waitFor();
    assert.equal(posts.length, 1);
  }
  const created = page.waitForResponse(
    r => r.request().method() === "POST" && r.url() === origin + "/api/shops",
    { timeout: 60_000 },
  );
  if (legacy) await verifyOwner();
  else await submit.click();
  phase = "shop submission";
  assert.equal((await created).status(), 200);
  await page.waitForURL(url => url.origin === origin && url.pathname === "/shops/setup");
  const owner = await admitted(page);
  assert.equal(owner.user.email, email);
  assert.equal(owner.ownerVerified, true);
  assert(owner.activeShopId);
  const footer = await page.evaluate(async ({ shopId, token }) => {
    const reply = await fetch("/api/shops/" + shopId + "/invoice-format", {
      headers: { Authorization: "Bearer " + token },
    });
    return (await reply.json()).footerNote;
  }, { shopId: owner.activeShopId, token: owner.accessToken });
  assert.equal(footer, "Thank you from Account smoke");
  assert.deepEqual(results, legacy ? [403, 200] : [200]);
  assert.equal(posts.length, beforeVerification + 1);
  if (legacy) assert.deepEqual(posts[0], posts[1]);
  assert.equal(posts[0].name, "Account smoke");
  assert.equal(posts[0].taxProfile.taxRegime, "Unregistered");
  assert.equal(posts[0].state, "KA");
  assert.equal(posts[0].firstShop, true);
  assert.deepEqual(starts, [{ requireMfa: true, forceFresh: false }]);
  assert.equal(await page.evaluate(() => sessionStorage.getItem("retail.account.owner")), null);
  return { owner, draft: posts[0] };
}

async function invite(owner) {
  phase = "invitation registration";
  const address = "guest-" + randomUUID() + "@sankrav.test";
  const result = await call(
    "shops/" + owner.activeShopId + "/invitations",
    owner.accessToken,
    { email: address, role: "Staff" },
  );
  assert([200, 201, 202].includes(result.status));
  assert(!JSON.stringify(result.data).includes(address));
  phase = "invitation email";
  const body = await messageText(address);
  const link = body.match(
    /https:\/\/accounts\.sankrav\.test:8443\/Account\/Invitation#[\w.-]+/,
  )[0];
  const code = body.match(/\b\d{8}\b/)[0];
  const invited = await context.browser().newContext();
  try {
    phase = "invitee registration";
    const invitePassword = "Test-" + randomUUID() + "-A8!";
    const guest = await invited.newPage();
    guest.setDefaultTimeout(22_000);
    await guest.goto(link);
    await guest.locator("#create-name").fill("Test Cashier");
    await guest.locator("#create-password").fill(invitePassword);
    await guest.locator("#invitation-register [name=accepted]").check();
    await guest.locator("#invitation-code").fill(code);
    await guest.locator("#invitation-register button[type=submit]").click();
    phase = "invitee enrolment";

    await enroll(guest);
    phase = "join";
    watch(guest);
    // Inspect the first completion before the app redirects to ordinary sign-in.
    let membership;
    await guest.exposeFunction("recordMembership", (userId, shopId) => {
      membership = { userId, shopId };
    });
    await guest.addInitScript((retail) => {
      if (location.origin !== retail) return;
      const send = window.fetch;
      window.fetch = async (...args) => {
        const response = await send(...args);
        if (new URL(response.url).pathname === "/api/identity/complete") {
          const body = await response.clone().json().catch(() => ({}));
          if (body.outcome === "joined" && body.session === null) {
            await window.recordMembership(body.userId, body.shopId);
          }
        }
        return response;
      };
    }, origin);
    const completeInvitation = async () => {
      await guest.locator("#invitation-continue button").click();
      await guest.waitForURL(url =>
        url.pathname === "/Account/ContinueAs" || url.pathname === "/login",
      );
      if (new URL(guest.url()).pathname === "/Account/ContinueAs")
        await resume(guest);
    };
    await Promise.all([
      guest.waitForRequest(origin + "/api/identity/start"),
      completeInvitation(),
    ]);
    phase = "ordinary sign-in after joining";
    assert.equal(membership?.shopId, owner.activeShopId);
    await guest.waitForURL(url =>
      url.pathname === "/Account/ContinueAs" ||
      (url.origin === origin && !["/join", "/login"].includes(url.pathname)),
    );
    if (new URL(guest.url()).pathname === "/Account/ContinueAs")
      await resume(guest);
    const joined = await admitted(guest);
    assert.equal(joined.user.id, membership.userId);
    assert.equal(joined.user.email, address);
    assert.equal(joined.activeShopId, owner.activeShopId);
    assert.equal(joined.shops[0].role, "Staff");
    assert.equal(joined.shops[0].shopName, "Account smoke");
    assert.equal(new URL(guest.url()).hash, "");
  } finally {
    await invited.close();
  }
}

try {
  watch(page);
  if (process.env.RETAIL_TEST_LEGACY_SESSION === "1") {
    // Simulate a pre-upgrade completion without a hint. All server calls still use real credentials.
    await page.addInitScript(() => {
      const send = window.fetch;
      window.fetch = async (...args) => {
        const headers = args[0] instanceof Request ? args[0].headers : args[1]?.headers;
        if (headers instanceof Headers) headers.delete("X-Retail-Entry");
        else if (headers) delete headers["X-Retail-Entry"];
        const response = await send(...args);
        if (new URL(response.url).pathname !== "/api/identity/complete") return response;
        const body = await response.clone().json();
        if (body.session?.ownerVerified !== false) return response;
        delete body.session.ownerVerified;
        return Response.json(body);
      };
    });
  }
  await page.goto(origin + "/login");
  phase = "registration";
  await page.locator('a[href*="/Account/Create"]').click();
  assert.equal(new URL(page.url()).hostname, account);
  await page.locator("#create-name").fill("Retail Browser Test");
  await page.locator("#create-email").fill(email);
  await page.locator("#create-password").fill(password);
  await page.locator("[name=accepted]").check();
  await page.locator("form.auth-form button[type=submit]").click();
  phase = "email confirmation";
  await page.locator("#verify-code").waitFor();
  await page
    .locator("#verify-code")
    .fill((await messageText(email)).match(/\b\d{6}\b/)[0]);
  const { owner, draft } = await createFirstShop();
  phase = "retry first shop";
  const retry = await call("shops", owner.accessToken, draft);
  assert.equal(retry.data.activeShopId, owner.activeShopId);
  const strong = await appSession("android");
  const other = await appSession("ios");
  for (const session of [strong, other]) {
    assert.equal(session.user.id, owner.user.id);
    assert.equal(session.activeShopId, owner.activeShopId);
  }
  assert.notEqual(other.sessionId, strong.sessionId);
  await invite(retry.data);
  phase = "sign out";
  assert.equal(
    (
      await call("auth/token/revoke", strong.accessToken, {
        refreshToken: strong.refreshToken,
      })
    ).status,
    204,
  );
  console.log(
    "PASS: automatic sign-in, direct owner setup, fresh sign-in with 2FA, Android and iOS browser hand-offs, replay refusal, first shop and invoice settings, staff join and logout",
  );
} catch (error) {
  console.error(
    "Local Account check failed",
    phase,
    error.name,
    JSON.stringify(responses),
  );
  process.exitCode = 1;
} finally {
  await context.close();
}
