using Microsoft.EntityFrameworkCore;
using Sankrav.Retail.Infrastructure.Data;

namespace Sankrav.Retail.Infrastructure.Licensing;

/// <summary>What the retained evidence says about a shop's licence, read in one statement while the shop fence is held.</summary>
internal sealed record ShopLicenceFacts(
    Guid ShopId,
    DateTimeOffset? CutoffAt,
    DateTimeOffset? ShopIssuedAt,
    DateTimeOffset? AccountIssuedAt,
    Guid? SlotAssignment,
    Guid? Replacement,
    Guid? ReplacementException,
    string? ReplacementExceptionLeg)
{
    // A cutoff ends only a paid term, and the signed head gates only a shop that could trade.
    // Raw SQL reason: PostgreSQL JSON projection and set-returning functions, joined so one round trip reads every fact.
    internal static IQueryable<ShopLicenceFacts> Query(ApplicationDbContext db, Guid shopId) =>
        db.Database.SqlQuery<ShopLicenceFacts>($"""
            SELECT s.shop_id,
                CASE WHEN s.basis = 'Paid' AND s.term_id IS NOT NULL THEN (
                    SELECT least(public.transfer_source_cutoff(s.shop_id, s.affiliation_request_id), min(c.cutoff_at))
                    FROM public.merchant_coverage_exception_cutoffs c
                    WHERE c.shop_id = s.shop_id AND c.account_id = s.account_id
                        AND c.affiliation_request_id = s.affiliation_request_id AND c.term_id = s.term_id) END AS cutoff_at,
                p.shop_issued_at, p.account_issued_at,
                (h.head->>'slotAssignmentId')::uuid AS slot_assignment,
                (h.head->>'replacementId')::uuid AS replacement,
                (h.head->>'replacementExceptionId')::uuid AS replacement_exception,
                h.head->>'replacementExceptionLeg' AS replacement_exception_leg
            FROM public.shop_license_states s
            LEFT JOIN public.merchant_licence_proof_issuance({shopId}) p ON true
            LEFT JOIN public.license_grant_evidence e ON e.event_id = s.evidence_id
            CROSS JOIN LATERAL (SELECT CASE WHEN s.state IN ('Active', 'Grace') AND s.term_id IS NOT NULL
                THEN convert_from(e.payload, 'UTF8')::jsonb->'shop' END AS head) h
            WHERE s.shop_id = {shopId}
            """);
}
