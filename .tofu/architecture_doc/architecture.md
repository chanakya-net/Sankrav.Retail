# Retail Dev infrastructure boundaries

## Ownership

The [Retail owner](../README.md) applies both states manually. Restrict the plan identity to main.
Pull requests must validate without Azure credentials or remote state. Keep the retired writer disabled.

Sankrav.Garage owns Common. Coordinate firewall access, connection limits and restores across products.
Keep schema ownership with the migrator. Runtime must never own tables, bypass RLS or write migration
history. Neither identity gets Common administration rights.

Sankrav.Identity owns the shared cluster, ingress, certificates, network policy, secret delivery and migrations.
[Retail releases](../../deploy/k3s/README.md#release) may change only Retail apps.

## Hosted Account

Trust forwarded headers only after verifying the cluster peer and host. Rebuild them to preserve the
external origin at the API. Block internal routes on the browser host. Restrict the receiver to the two
signed delivery endpoints and their HEAD probes.

Keep Publisher's mutual TLS key and certificate in the vault and registration credentials in memory.
Never log callback URLs, signatures or tokens. Identity operators own approval and activation.
Credential-free probes cannot prove sign-in. Recover the Data Protection ring from the cluster disk,
not the former `retail-keys` share. Losing the ring interrupts pending sign-ins.

## Release invariants

Migrate the same commit before release. Keep one active API replica until SignalR has a backplane.
Keep HSN Finder private to the API and single-instance because rate limits apply per process.

Separate audit table administration from API read and append access. Keep audit retention independent
of merchant file lifecycles. Review immutability changes directly in Azure. Removing the patch from
state leaves the policy in force.

Verify remote subscriptions and payments separately after deployment.
