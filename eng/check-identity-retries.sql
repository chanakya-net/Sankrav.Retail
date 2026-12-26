-- psql returns 3 when parked work requires an operator.
\set ON_ERROR_STOP on
SELECT sum(parked)>0 AS alert FROM (SELECT count(*) AS parked FROM account_signals WHERE failed AND background_attempts>=12 UNION ALL SELECT count(*) FROM account_reviews WHERE delivery_parked) counts \gset
\if :alert
  \echo 'Identity delivery parked. Investigate the provider, credentials and capacity before resuming.'
  DO $$ BEGIN RAISE EXCEPTION 'Identity delivery parked'; END $$;
\endif
