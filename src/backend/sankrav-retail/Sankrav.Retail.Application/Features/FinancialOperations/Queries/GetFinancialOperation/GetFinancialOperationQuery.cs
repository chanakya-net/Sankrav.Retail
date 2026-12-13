using Sankrav.Retail.Application.Common.Security;

namespace Sankrav.Retail.Application.Features.FinancialOperations.Queries.GetFinancialOperation;

public sealed record GetFinancialOperationQuery(
    Guid UserId,
    Guid ShopId,
    string OperationType,
    string OperationKey,
    SessionClaims? Session = null)
{
    public override string ToString() => nameof(GetFinancialOperationQuery);
}
