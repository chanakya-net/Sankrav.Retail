// Disposable local Identity + Retail stacks only. No traces, URLs, sessions or mail contents in output.
import { chromium } from "@playwright/test";
import {
  createHash,
  createHmac,
  randomUUID,
  X509Certificate,
} from "node:crypto";
import { readFileSync } from "node:fs";
import { homedir } from "node:os";
import { strict as assert } from "node:assert";

const origin = "https://retail.sankrav.test:9443";
const account = "accounts.sankrav.test";
const {
  RETAIL_HTTPS_PORT = "9443",
  IDENTITY_HTTPS_PORT = "8443",
  IDENTITY_MAIL_PORT = "8125",
  IDENTITY_CERT_FILE,
  RETAIL_IDENTITY_DIR,
} = process.env;
const pins = [
  (RETAIL_IDENTITY_DIR ?? homedir() + "/.local/share/retail-private/identity") +
    "/tls.crt",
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
    "--host-resolver-rules=MAP retail.sankrav.test:9443 127.0.0.1:" +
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

function completion(target) {
  return target
    .waitForResponse((r) => r.url() === origin + "/api/identity/complete")
    .then((r) => r.json())
    .catch(() => null);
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
}

async function appSession(channel, requireMfa) {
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
    requireMfa,
    forceFresh: false,
  });
  assert.equal(new URL(signInUrl).origin, origin);
  await app.goto(signInUrl);
  await app.waitForURL((url) => url.hostname === account);
  await resume(app);
  if (requireMfa) {
    phase = "guided two-step";
    await enroll(app);
    await app.locator("#continue-product").click();
  }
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
    const outcome = completion(guest);
    await guest.locator("#invitation-continue button").click();
    await guest.waitForURL(
      (url) =>
        url.pathname === "/Account/ContinueAs" || url.pathname === "/login",
    );
    if (new URL(guest.url()).pathname === "/Account/ContinueAs")
      await resume(guest);
    const joined = await outcome;
    assert.equal(joined.outcome, "signed-in");
    assert.equal(joined.session.activeShopId, owner.activeShopId);
    assert.equal(joined.session.shops[0].role, "Staff");
    assert.equal(joined.session.shops[0].shopName, "Account smoke");
    assert.equal(new URL(guest.url()).hash, "");
  } finally {
    await invited.close();
  }
}

try {
  watch(page);
  await page.goto(origin + "/login");
  await page
    .getByRole("button", { name: "Continue with Sankrav Account" })
    .click();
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
  const completed = completion(page);
  await page.locator("#confirmation button[type=submit]").click();

  phase = "central sign-in after registration";
  await page.locator('a.btn-link[href*="/Account/SignIn"]').click();
  await page.locator("#signin-identifier").fill(email);
  await page.locator("#signin-password").fill(password);
  await page
    .locator("form.auth-form:has(#signin-password) button[type=submit]")
    .click();
  phase = "web callback";
  await page.waitForURL(
    (url) =>
      url.pathname === "/Account/ContinueAs" || url.pathname === "/login",
  );
  if (new URL(page.url()).pathname === "/Account/ContinueAs")
    await resume(page);
  const first = await completed;
  assert.equal(first.outcome, "signed-in");
  assert.equal(first.session.activeShopId, null);
  const shop = {
    firstShop: true,
    name: "Account smoke",
    address: "42 Ring Road",
    city: "Bengaluru",
    state: "Karnataka",
    pincode: "560001",
  };
  phase = "owner check";
  assert.equal(
    (await call("shops", first.session.accessToken, shop)).status,
    403,
  );
  const strong = await appSession("android", true);
  assert.equal(strong.user.id, first.session.user.id);
  phase = "first shop";
  const created = await call("shops", strong.accessToken, shop);
  assert([200, 201].includes(created.status));
  assert(created.data.activeShopId);
  phase = "retry first shop";
  const retry = await call("shops", created.data.accessToken, shop);
  assert.equal(retry.data.activeShopId, created.data.activeShopId);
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
    "PASS: web registration, verified email, owner challenge, app binding, replay refusal, first shop, staff join and logout",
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
