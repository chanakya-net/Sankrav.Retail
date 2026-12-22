using Sankrav.Retail.Domain.Enums;
using Sankrav.Retail.Domain.ValueObjects;

namespace Sankrav.Retail.Tests.Fixtures;

internal static class TestSupplierProfiles
{
    public static SupplierGstProfile Karnataka { get; } =
        SupplierGstProfile.Create(SupplierRegistrationType.Unregistered, null, "29", null, null).Value;
}
