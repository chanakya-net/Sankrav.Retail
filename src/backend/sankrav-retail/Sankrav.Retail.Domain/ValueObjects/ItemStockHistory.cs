namespace Sankrav.Retail.Domain.ValueObjects;

public sealed record ItemStockHistory(bool HasMovements)
{
    public static ItemStockHistory None { get; } = new(false);
}
