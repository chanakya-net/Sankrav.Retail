-- Run as an operator after investigating an Account stream alert. Pass the
-- verified issuer and last good position. Never skip an unverified position.
\set ON_ERROR_STOP on
BEGIN;
SET LOCAL lock_timeout = '5s';
SELECT position, uncertain, quarantined
FROM account_streams WHERE issuer = :'issuer' FOR UPDATE;

-- An empty RETURNING result means stop. The worker must have revoked every old
-- session before it may retry the snapshot. Do not advance the cursor here.
UPDATE account_streams s
SET quarantined = false, uncertain = true, revoked_through = NULL
WHERE s.issuer = :'issuer' AND s.position = :'last_good_position'::bigint
  AND s.quarantined
  AND NOT EXISTS (
    SELECT FROM account_links l JOIN auth_sessions a ON a.account_link_id = l.id
    WHERE l.issuer = s.issuer AND a.revoked_at IS NULL
  )
RETURNING position, uncertain, quarantined;
COMMIT;
