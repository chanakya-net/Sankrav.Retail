# Licensing Service Architecture

Scope: `src/backend/licensing/`. Commands and configuration traps: [README](../README.md). Peers: [merchant backend](../../sankrav-retail/architecture_doc/architecture.md), [shared](../../shared/architecture_doc/architecture.md), [admin web](../../../frontend/licensing/architecture_doc/architecture.md), [infrastructure](../../../../.tofu/architecture_doc/architecture.md).

## Boundaries and wire contracts

Require signed merchant owner decisions before creating affiliations or trials. Keep offline permit
authority with the merchant. Preserve wire bytes and refusal semantics across independently deployed
services. Never regenerate expected responses to conceal incompatibility.

## Controller, binding, and Wolverine traps

Check authority before validating input to prevent unauthorized callers probing validation rules.
Invitation management must authorize before its request gate so the correct refusal and audit reason win.
Keep administrator and merchant errors distinct. Do not let MVC bind parameters before signed body
verification. Preserve invariant parsing and reject form binding.

Wolverine creates a separate message scope. Use typed clock wrappers because keyed dependencies can be
ignored. Use scoped wrappers for values that generated code could capture as singletons. Register concrete
dependencies via factories or interfaces to prevent unexpected self-construction.

## Lock orders, transactions, and persistence traps

- Lock provider identity and session before the billing account, then involved shop trial or coverage rows.
  Keep gateway, merchant and SMTP calls outside SQL transactions.
- Preserve the physical-session SMTP lock across the sending commit. A transaction lock releases too soon.
  Use [transaction-scoped settings](../../shared/architecture_doc/architecture.md#postgresql-persistence)
  elsewhere. Billing notifications need a persistent connection outside transaction-mode poolers.
- Consume publication TOTP in a separately committed transaction so a failed publication cannot revive proof.
  Never move the confirmed enforcement timestamp backwards.

## Security and operational limits

Use database rate budgets because middleware timers can outlive stopped hosts. Redact before telemetry export.
Plan retention for delegation replay evidence.

**Refund approval does not settle a refund.** Outside Development and Testing, approval reserves the balance and
records access treatment without sending anything to the gateway. Automatic dispatch is limited to the local
simulator or Razorpay Test in those two environments. Verify settlement separately.
