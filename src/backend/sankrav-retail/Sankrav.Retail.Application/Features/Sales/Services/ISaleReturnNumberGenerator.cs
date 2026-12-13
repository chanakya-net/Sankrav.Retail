namespace Sankrav.Retail.Application.Features.Sales.Services;

public interface ISaleReturnNumberGenerator
{
    string Generate(DateOnly businessDate);
}
