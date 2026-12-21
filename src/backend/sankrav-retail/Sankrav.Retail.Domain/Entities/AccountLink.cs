namespace Sankrav.Retail.Domain.Entities;

public sealed class AccountLink
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public required string Issuer { get; set; }
    public required string Subject { get; set; }
    public DateTimeOffset LinkedAt { get; set; }
    public DateTimeOffset? LinkAcknowledgedAt { get; set; }
    public DateTimeOffset? ProtectionAcknowledgedAt { get; set; }
    public bool Retired { get; set; }
    public long ProfileVersion { get; set; }
    public long ContactVersion { get; set; }
    public long ProjectedAt { get; set; }
}

public sealed record AccountTombstone(string Issuer, string Subject, string Sid, DateTimeOffset RetainUntil)
{
    public override string ToString() => nameof(AccountTombstone);
}

public sealed class AccountCursor
{
    public required string Issuer { get; set; }
    public long Position { get; set; }
    public bool Uncertain { get; set; }
    public bool Quarantined { get; set; }
}
