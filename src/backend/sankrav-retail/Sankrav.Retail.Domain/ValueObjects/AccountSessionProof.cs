namespace Sankrav.Retail.Domain.ValueObjects;

public sealed record AccountSessionProof(
    Guid LinkId,
    string Sid,
    long Revision,
    DateTimeOffset Expires,
    DateTimeOffset Verified,
    bool Strong,
    string Channel,
    Guid? InstallationId)
{
    public override string ToString() => nameof(AccountSessionProof);
}
