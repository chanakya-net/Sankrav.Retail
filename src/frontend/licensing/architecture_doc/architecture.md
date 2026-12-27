# Admin Web Architecture

## Session, cross-tab, and state invariants

Keep credentials in HttpOnly cookies. Never register a service worker or renew in the background,
which defeats idle expiry. Serialize cookie changes across tabs and share only non-secret coordination data.
Let operators retry network errors, timeouts, throttling and server failures in place. Redirect only when the session ends.

Strip invitation fragments immediately. Clear passwords, OTPs and recovery secrets on submission, error or page exit.
Save the exact payload and operation key under the operator and relevant account or order before sending.
Reuse both after reloads, lost responses or tab changes to prevent duplicate operations.

## API proxy and lookup boundaries

Limit HTTP to `/api/admin` and WebSocket upgrades to approved live routes. Reject ambiguous paths,
including encoded separators. Verify the public host, preserve browser Origin for CSRF checks and prohibit caching.

Use purpose-specific, session-bound POST lookups with CSRF protection. Never expose a directory dump.
Discard pending results when scope, session or permissions change.
