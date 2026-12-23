# Retail Dev infrastructure boundaries

[Operator procedure](../README.md) · [Bootstrap](../bootstrap/main.tf) · [Dev root](../envs/dev/main.tf)

## Ownership

Bootstrap creates the Retail group, versioned state storage, environment-bound GitHub identities and Retail-scoped custom roles. Bootstrap and Dev use separate state containers. Plan reads Dev state, infrastructure apply writes it, and routine deploy can update only the selected apps and migration job. Credentials and real variable files stay outside the repository.

Common owns its server, database definitions, firewall and administration. Retail's configuration takes the fixed Common endpoint and supplies a database name, distinct object IDs for runtime and migration, and advertised addresses to the Common owner. Database SQL verifies Entra mappings and rejects cross-product access. The migrator owns the schema. Runtime cannot own tables, bypass RLS or write migration history. Never grant Retail's delivery identities administrative privileges on Common. Confirm connection headroom during overlapping revisions and coordinate backup restoration with other Common users.

## Hosted Account

The public web entry accepts one browser origin and a separate receiver host. The receiver routes only the two signed delivery endpoints and their HEAD probes over internal TCP. The browser origin blocks internal paths. Health probes use a dedicated route. Trust the actual ingress networks and reconstruct forwarded headers only after validating the peer and host. The browser's HTTPS API hop must route using the internal destination host and preserve the verified external origin for the API.

Publisher authenticates Retail by mutual TLS. Its certificate and private key are vault references, mounted as files in the API container. Registration credentials live in memory. The API loads the certificate on startup. The separate persistent Azure Files share holds the ASP.NET Data Protection key ring. Losing it invalidates in-flight authentication. The environment's managed identity mounts that share. Avoid changing the environment identity or replacing the environment during a routine rollout.

The Identity operator owns registration, approval, activation and credential delivery. The Retail pipeline probes both hosts without a user credential. Healthy ingress alone cannot prove a successful login. Protect callback URLs, request signatures and tokens from logs.

## Release invariants

Application releases own images. Infrastructure plans use the existing live images and reject unready revisions. Pull-request planning uses a read-only, no-refresh preview because full AzureRM refresh can require secret-listing access. Before an apply the pipeline rechecks the reviewed change digest, image continuity, mail references and live ingress. The private receiver mapping uses an AzAPI patch because the AzureRM ingress block does not describe secondary ports. Verify the receiver probes after each release.

Keep the API at one active replica until SignalR has a backplane. HSN Finder keeps caches and rate limits in process. Keep its ingress internal. The audit rotator runs separately from application releases. Its table permissions are distinct from the API's append/read permissions. Audit retention is isolated from tenant file lifecycles. Review any change to the audit container's immutability policy directly in Azure, as removing the patch from state does not remove the underlying policy.

Retail retains its own business rules, stored entitlement decisions and offline permits. There is no second application's deployment, database migration or test host in this release. A successful Retail deployment does not demonstrate remote subscription or payment functionality.
