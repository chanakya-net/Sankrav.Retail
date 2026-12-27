# Sankrav Retail mobile code review

**14 December 2026** · [main at c47a33b5c](https://github.com/chanakya-net/Sankrav.Retail/commit/c47a33b5cdb9b6277bc0af90564ee87aa969d742) · Android, iOS and iPadOS

**Historical recommendation — hold distribution.** The review covered both native apps, build and test tooling,
localization, relevant merchant API behavior and web and licensing interactions before fixes.
See the [original report](https://github.com/chanakya-net/Sankrav.Retail/blob/bf85cc04c838129a436d9ce0abd5c8bc569e8404/src/mobile/verification/mobile-code-review-2026-12-14.md) for evidence, priorities and reproduction steps.

Both Android images failed the [original checks](https://github.com/chanakya-net/Sankrav.Retail/actions/runs/49324330837).
[PR #1076](https://github.com/chanakya-net/Sankrav.Retail/pull/1076) maps findings to changes.
The [follow-up checks](https://github.com/chanakya-net/Sankrav.Retail/actions/runs/49352900698) passed on all platforms.
An uncertain party save now requires directory review. Cross-device duplicate prevention still needs API support.

## Findings before fixes

Of 46 findings, 12 were high, 32 medium and two low. Tests, live calls, logs or artifacts supported at least
part of 21 findings. The other 25 came from source review alone. Use the same IDs in the original report.

| ID | Severity | Platform | Finding |
|---|---|---|---|
| <a id="A1"></a>A1 | High | Both | A rejected first-shop request can trap the owner in recovery |
| <a id="A2"></a>A2 | High | iOS | A live role or shop change leaves the workspace on an obsolete account |
| <a id="A3"></a>A3 | High | Both | Failed local cleanup plus a failed revoke can restore a signed-out account |
| <a id="A4"></a>A4 | Medium | Android | Cancelling a screen read can cancel an in-flight credential rotation |
| <a id="A5"></a>A5 | Medium | Android | Resending a code can leave the previous code in the editor |
| <a id="A6"></a>A6 | Medium | Android | SMS normalization changes the meaning of a national number |
| <a id="A7"></a>A7 | Medium | iOS | Editing a verification address can restore the original login address |
| <a id="A8"></a>A8 | Medium | Both | Phone authentication can disappear or stop responding after a transient failure |
| <a id="A9"></a>A9 | Medium | iOS | The deletion request outcome is missing from the screen that starts it |
| <a id="A10"></a>A10 | Medium | iOS | Logout during rotation sends no revoke request |
| <a id="A11"></a>A11 | Medium | iOS | The first-shop form can save contradictory states and discard lookup edits |
| <a id="A12"></a>A12 | Medium | Both | GST status is missing from some review paths |
| <a id="B1"></a>B1 | High | Both | An applied trial receipt can lock out a paid shop |
| <a id="B2"></a>B2 | High | Both | The subscription timeline can promise trading while authority is unavailable |
| <a id="B3"></a>B3 | Medium | Both | Trading denial messages do not match server codes |
| <a id="B4"></a>B4 | Medium | Both | Workspace subscription data is accepted for the wrong shop |
| <a id="B5"></a>B5 | Medium | Both | Another device's pending trial is treated as this device's uncertain submission |
| <a id="B6"></a>B6 | Medium | iOS | Pending entitlement can be mislabelled as a role or eligibility failure |
| <a id="B7"></a>B7 | Medium | Android | Affiliation polling can stop or return to account selection |
| <a id="B8"></a>B8 | High | Both | A denied affiliation request can trap the shop on an inaccessible account |
| <a id="P1"></a>P1 | High | Both | An uncertain save can create duplicate parties |
| <a id="P2"></a>P2 | High | Both | Manual entry can silently lose the GST number |
| <a id="P3"></a>P3 | Medium | Both | Edits can submit a stale GST lookup receipt |
| <a id="P4"></a>P4 | Medium | iOS | Phone, credit and tax validation diverge from the API |
| <a id="P5"></a>P5 | Medium | Both | Edits made while saving can disappear |
| <a id="P6"></a>P6 | Medium | Both | Full directories are loaded, filtered and laid out eagerly |
| <a id="P7"></a>P7 | Medium | Both | Party operations ignore retry deadlines |
| <a id="P8"></a>P8 | Low | Android | Party balances use binary floating point |
| <a id="D1"></a>D1 | High | Both | Negative revenue becomes zero |
| <a id="D2"></a>D2 | High | Both | Gross profit can show a net profit comparison |
| <a id="D3"></a>D3 | High | Both | Unavailable data looks like a real zero balance |
| <a id="D4"></a>D4 | Medium | Both | Invalid custom dates leave stale results or a stuck spinner |
| <a id="D5"></a>D5 | Medium | Both | Presets shift with the device time zone |
| <a id="D6"></a>D6 | Low | Both | Urgent alerts can be pushed off the first page |
| <a id="U1"></a>U1 | Medium | Both | Customer editing loses its insertion point when the layout changes |
| <a id="U2"></a>U2 | Medium | iOS | The compact dashboard can ignore a reserved screen region |
| <a id="U3"></a>U3 | Medium | Both | Chart and period controls can be too small to use independently |
| <a id="U4"></a>U4 | Medium | Both | A localized interface still shows English operational messages |
| <a id="U5"></a>U5 | Medium | Both | Navigation advertises unavailable actions and inconsistent manager access |
| <a id="U6"></a>U6 | Medium | Both | Unsubmitted business drafts do not survive process recreation consistently |
| <a id="Q1"></a>Q1 | High | Android | The large-text assertion fails the required mobile gate |
| <a id="Q2"></a>Q2 | Medium | Both | Snapshot checks miss broken workspace layouts |
| <a id="Q3"></a>Q3 | Medium | Android | Main-thread violations only produce logs |
| <a id="Q4"></a>Q4 | Medium | Both | The workspace tests can pass with the wrong wire contract |
| <a id="Q5"></a>Q5 | Medium | Both | Live recovery tests can succeed through test-only reauthentication |
| <a id="Q6"></a>Q6 | Medium | Both | Successful packaging does not validate the distribution endpoint |

<a id="limits"></a>

## Verification limits and remaining release work

Synthetic local onboarding recovered dropped shop and trial responses with one submission each for manual GST
and non-GST shops. Repeated party creates produced separate records. Deletion sign-in failed once and passed
on unchanged rerun. The cause remained unknown.

- Development limits and fixture licensing left production throttling, licensing transitions, payments, external
  GST lookup, real SMS delivery and the complete role matrix untested.
- Simulated layouts left [hardware qualification](README.md#hardware-and-release-checks), battery, store size,
  crash rates and device performance open.
- [Offline billing](../PLAN.md#offline-billing-is-a-launch-requirement) remained a separate release gate.
- Verify signing, private endpoints, store declarations and privacy for party and credit data. Deletion testing
  covered the request only. Erasure, statutory retention and operator approval still required verification.
