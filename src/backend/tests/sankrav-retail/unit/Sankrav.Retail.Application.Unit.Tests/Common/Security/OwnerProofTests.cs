using Sankrav.Retail.Application.Common.Interfaces;
using Sankrav.Retail.Application.Common.Security;
using NSubstitute;

namespace Sankrav.Retail.Application.Unit.Tests.Common.Security;

public sealed class OwnerProofTests
{
    private static readonly Guid Actor = Guid.NewGuid();
    private static readonly SessionClaims Session = new(Actor, Guid.NewGuid(), 0, 0, Guid.NewGuid(), "Staff");

    [Theory]
    [InlineData(true, true, null)]
    [InlineData(true, false, "Account.SecondFactorNeeded")]
    [InlineData(false, true, "Auth.SessionInvalidated")]
    public async Task OwnerWriteNeedsALiveSessionWithTwoStepProof(bool live, bool proved, string? refusal)
    {
        var denial = await CreateSut(live, proved).OwnerProofDenialAsync(Session, Actor, CancellationToken.None);

        Assert.Equal(refusal, denial?.Code);
    }

    [Fact]
    public async Task SomeoneElsesSessionIsRefused()
    {
        var denial = await CreateSut(live: true, proved: true).OwnerProofDenialAsync(Session, Guid.NewGuid(), CancellationToken.None);

        Assert.Equal("Auth.SessionInvalidated", denial?.Code);
    }

    private static ILiveSessionAuthority CreateSut(bool live, bool proved)
    {
        var sessions = Substitute.For<ILiveSessionAuthority>();
        sessions.IsValidAsync(Session, Arg.Any<CancellationToken>()).Returns(live);
        sessions.HasStrongProofAsync(Session, Arg.Any<CancellationToken>()).Returns(proved);
        return sessions;
    }
}
