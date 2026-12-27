# Sankrav Retail migration plan

## Scope and order

Keep licensing as a service name. Use the approved Retail wordmarks and receipt install tiles, with the charcoal Sankrav tile for Admin. Check translations, generated documents, communications and install metadata. Never rewrite customer data or baseline migrations.

Preserve database roles, Azure identifiers, cryptographic purposes and recovery keys. Coordinate hostname changes with DNS and certificate owners. Verify unconfigured environments, run both browser applications and check mail links and the custom hostname after rollout.

## Release sequence

- Before switching origins, finish queued offline sales and export any remaining local drafts. Browser storage, installed apps and authenticated sessions belong to an origin. They do not follow a DNS change. Keep the previous origin available for recovery until each device has been checked.
- Use the [release on the cluster](../deploy/k3s/README.md#release) for both APIs, both web clients and the GST Info Finder. Existing authenticator entries continue to use their original label. A new enrollment must show Sankrav Retail Admin. Check verification mail, password reset, invitations, admin MFA, offline sync, printed receipts and payment checkout.
- Keep the [DNS records of the cluster](../deploy/k3s/README.md#connection-settings). The platform renews the certificates.
- If a regression is found, pause the rollout, release the last known good commit again, and revert the public link setting separately. Keep both origins reachable during recovery. Never destroy the database, vault or storage to roll back branding.

## Compatibility checklist

- Check existing Dev resources by their resource IDs. The GitHub repository, published image paths and operational environment variables remain compatible with installed automation. Move local ignored configuration to the new project paths privately, including GST Info Finder settings. Do not copy credentials into example files.
- Keep persisted cookie names, signing audiences, token purposes, cryptographic labels, webhook headers, offline bundle formats, origin-local keys and analytics identifiers compatible. Cross-check encrypted payment recovery and signed service requests during a mixed-version deployment. Never rewrite previously issued records.
- Review downstream Tally masters before the first renamed export. Check existing customer company mappings to avoid duplicate stock groups. Update telemetry views for the renamed merchant service.
- If the address or the client certificate changes, follow [the steps for Identity](../deploy/k3s/README.md#if-the-address-or-the-client-certificate-changes).
