using ErrorOr;
using Sankrav.Retail.Application.Features.GstReturns.Gstr1.Model;
using Sankrav.Retail.Domain.Enums;

namespace Sankrav.Retail.Application.Features.GstReturns.Gstr1.Services;

public sealed class Gstr1SummaryProvider(Gstr1ReportLoader loader) : IGstr1SummaryProvider
{
    public async Task<ErrorOr<Gstr1SummaryDto>> GetSummaryAsync(
        Guid shopId,
        GstReturnType returnType,
        DateOnly periodStart,
        CancellationToken cancellationToken)
    {
        var loaded = await loader.LoadAsync(shopId, returnType, periodStart, "summary", cancellationToken);
        if (loaded.IsError)
        {
            return loaded.Errors;
        }

        var value = loaded.Value;
        return Gstr1ReportMapper.ToSummaryDto(value.Report, value.Period, value.FiguresHash, value.Today);
    }
}
