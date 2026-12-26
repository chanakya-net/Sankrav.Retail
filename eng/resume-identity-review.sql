\set ON_ERROR_STOP on
BEGIN;
UPDATE account_reviews SET delivery_attempts=0, delivery_parked=false, due=now()
WHERE issuer=:'issuer' AND case_id=:'case_id' AND revision=:'revision'::bigint AND sent<revision AND delivery_parked
RETURNING case_id,revision \gset resumed_
COMMIT;
