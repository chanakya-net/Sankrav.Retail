# Retail Dev infrastructure boundaries

[Operator procedure](../README.md) · [Bootstrap](../bootstrap/main.tf) · [Dev root](../envs/dev/main.tf) ·
[Cluster](../../deploy/k3s/README.md)

## Ownership

Bootstrap creates the Retail group, the versioned state storage, the GitHub identities, the Retail-scoped custom roles, and the trust that
lets the cluster's service accounts use Retail's identities. Bootstrap and Dev use separate state containers. The owner applies both by
hand. No workflow signs in to Azure any more. The former infrastructure writer is retained without Azure roles or GitHub federation.
The plan and application deployment identities remain separate from that retired identity.
The plan identity trusts only main. Pull requests must validate without Azure credentials or remote state.
Credentials and real variable files stay outside the repository.

Common owns its server, database definitions, firewall and administration. Retail's configuration only names the Common endpoint, its
database and distinct object IDs for runtime and migration. Database SQL verifies the Entra mappings and rejects access from other products.
The migrator owns the schema. Runtime cannot own tables, bypass RLS or write migration history. Never grant Retail's identities
administrative privileges on Common. Coordinate connection limits and restores with the other users of Common.

The platform in Sankrav.Identity owns the cluster, its web addresses, certificates, network rules and the copying of secrets. It also runs
the database migration. Retail's release can only change Retail's own apps.

## Hosted Account

The public web entry accepts one browser origin and a separate receiver host. The receiver routes only the two signed delivery endpoints
and their HEAD probes to a private port of the API. The browser origin blocks internal paths. Health probes use a dedicated route. Trust
only the cluster's own network, and rebuild forwarded headers only after validating the peer and host. The API must see the verified
external origin.

Publisher authenticates Retail by mutual TLS. Its certificate and private key come from the vault and are mounted as files in the API
container. Registration credentials live in memory. The API loads the certificate on startup. The ASP.NET Data Protection key ring is on
the product's disk of the cluster. Losing it invalidates sign-ins that are under way. The Azure Files share `retail-keys` held it on the
former hosting. No app uses the share now.

The Identity operator owns registration, approval, activation and credential delivery. The release probes both hosts without a user
credential. That alone cannot prove a successful login. Protect callback URLs, request signatures and tokens from logs.

## Release invariants

Application releases own the images, and this configuration names none. The build stores the scanned digests, and the platform and the
release take them from there. The migration of a commit runs before its release.

Keep the API at one active replica until SignalR has a backplane. HSN Finder keeps caches and rate limits in process. Only the API may
reach it. The audit job in `deploy/k3s/audit.yaml` has its own identity. Its table permissions are distinct from the API's append and read
permissions. Audit retention is isolated from tenant file lifecycles. Review any change to the audit container's immutability policy
directly in Azure, as removing the patch from state does not remove the underlying policy.

Retail retains its own business rules, stored entitlement decisions and offline permits. There is no second application's deployment,
database migration or test host in this release. A successful Retail deployment does not demonstrate remote subscription or payment
functionality.
