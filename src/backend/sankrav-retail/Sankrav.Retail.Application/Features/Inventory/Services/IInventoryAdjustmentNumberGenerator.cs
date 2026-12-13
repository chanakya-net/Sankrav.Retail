namespace Sankrav.Retail.Application.Features.Inventory.Services;

public interface IInventoryAdjustmentNumberGenerator
{
    string Generate(DateOnly businessDate);
}
