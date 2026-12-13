using Sankrav.Retail.Domain.Enums;
using Sankrav.Retail.Domain.ValueObjects;

namespace Sankrav.Retail.Application.Features.GstReturns.Gstr2b.Matching;

public sealed record Gstr2bMatchPlan(
    IReadOnlyList<Gstr2bPlannedMatch> Matches,
    IReadOnlySet<Guid> SupersededLineIds);

public sealed record Gstr2bPlannedMatch(
    string MatchKey,
    Gstr2bMatchOutcome Outcome,
    Guid? Gstr2bLineId,
    Guid? SupplierBillId,
    Gstr2bDifference Differences,
    Gstr2bAmounts AmountDifferences,
    bool IsUserConfirmed);

public sealed record ConfirmedPair(Guid Gstr2bLineId, Guid SupplierBillId);
