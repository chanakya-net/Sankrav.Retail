# Sankrav Retail migration plan

## Scope and order

1. Inventory tracked source, branded strings (including translated spellings), public assets, generated links, XML and PDF exports, checkout, notification templates, mail, SMS, MFA, browser storage, identities, tests, deployment and infrastructure. Leave unrelated local work and live services untouched.
2. Move merchant source and test roots to sankrav-retail. Rename .NET projects, assemblies, namespaces, solutions, internal visibility, reflection references, resource lookup, migrations' current model snapshots, Docker entry points, Wolverine generation and CI path selection. Use Sankrav.Retail, Sankrav.Retail.Admin and Sankrav.Retail.Shared. Keep licensing as a functional service name.
3. Set the merchant and admin web packages to sankrav.retail and sankrav.retail.admin. Move shared imports, exports, fonts, build assets, TS path aliases, Bun lock entries and tests together to @sankrav.retail. Update translated UI, document titles, install metadata, sign-in and compact navigation. Use the approved Retail wordmarks and receipt install tiles, with the charcoal Sankrav tile for Admin.
4. Update customer and administrator communication, reports, MFA label and identity metadata. Preserve database roles, existing Azure IDs, signing audiences, encrypted data purposes, recovery keys, browser storage and service worker coordination keys. Keep immutable baseline migrations byte-identical. No automatic product-name substitution inside customer data.
5. Implement the Dev custom hostname as an explicit deployment input. Keep DNS and certificate renewal with their current owners. Protect the binding during infrastructure changes, route merchant mail through the configured URL, and smoke-test the hostname after releases. Keep local and unconfigured environments functional.
6. Run fresh builds, unit and integration suites, both browser applications, locale scans, delivery and infrastructure tests. Review all remaining references by purpose. Open a PR with verification results and any incomplete checks. Make no live changes in this PR preparation.

## Release sequence

- Before switching origins, finish queued offline sales and export any remaining local drafts. Browser storage, installed apps and authenticated sessions belong to an origin. They do not follow a DNS change. Keep the previous origin available for recovery until each device has been checked.
- Use the [single Dev release](../.tofu/README.md#one-run-for-a-complete-release) for both APIs, both web clients and the GST Info Finder. Existing authenticator entries continue to use their original label. A new enrollment must show Sankrav Retail Admin. Check verification mail, password reset, invitations, admin MFA, offline sync, printed receipts and payment checkout.
- Follow the Dev infrastructure runbook for DNS validation, certificate binding, import and review. Keep deployment settings outside Git. Preserve the direct Azure hostname for diagnostics.
- If a regression is found, pause the rollout, restore last known good image digests as a group, and revert the public link setting separately. Keep both origins reachable during recovery. Never destroy the database, vault, storage or Container Apps environment to roll back branding.

## Compatibility checklist

- Check existing Dev resources by their resource IDs. The GitHub repository, published image paths and operational environment variables remain compatible with installed automation. Move local ignored configuration to the new project paths privately, including GST Info Finder settings. Do not copy credentials into example files.
- Keep persisted cookie names, signing audiences, token purposes, cryptographic labels, webhook headers, offline bundle formats, origin-local keys and analytics identifiers compatible. Cross-check encrypted payment recovery and signed service requests during a mixed-version deployment. Never rewrite previously issued records.
- Review downstream Tally masters before the first renamed export. Check existing customer company mappings to avoid duplicate stock groups. Update telemetry views for the renamed merchant service.
- Use the [Dev hostname runbook](../.tofu/README.md#sankrav-retail-merchant-hostname-cutover) after review. Keep Azure's generated hostname available and protect the imported binding even when rolling back images.
