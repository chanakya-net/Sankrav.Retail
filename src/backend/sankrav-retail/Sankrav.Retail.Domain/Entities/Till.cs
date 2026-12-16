using ErrorOr;
using Sankrav.Retail.Domain.Common;

namespace Sankrav.Retail.Domain.Entities;

public sealed class Till : BaseEntity
{
    public Guid ShopId { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public string NormalizedName { get; private set; } = string.Empty;
    public Guid CreatedBy { get; private set; }
    public Guid? OwnerUserId { get; private set; }
    private Till() { }

    public static ErrorOr<Till> CreatePersonal(Guid shopId, Guid ownerUserId, string name, DateTimeOffset now)
    {
        if (shopId == Guid.Empty || ownerUserId == Guid.Empty || string.IsNullOrWhiteSpace(name) || name.Trim().Length > 100)
        {
            return Common.Errors.Till.NameInvalid;
        }

        return new Till
        {
            ShopId = shopId,
            Name = name.Trim(),
            NormalizedName = name.Trim().ToUpperInvariant(),
            CreatedBy = ownerUserId,
            OwnerUserId = ownerUserId,
            CreatedAt = now
        };
    }

    public ErrorOr<Success> Rename(string name)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > 100)
        {
            return Common.Errors.Till.NameInvalid;
        }

        var trimmed = name.Trim();
        Name = trimmed;
        NormalizedName = trimmed.ToUpperInvariant();
        return Result.Success;
    }
}
