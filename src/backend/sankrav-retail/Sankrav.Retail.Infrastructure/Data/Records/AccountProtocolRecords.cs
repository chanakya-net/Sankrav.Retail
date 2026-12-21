namespace Sankrav.Retail.Infrastructure.Data.Records;

internal sealed class AccountAttemptsRecord
{
    public required string Handle { get; set; }
    public string? Payload { get; set; }
    public DateTimeOffset Expires { get; set; }
    public short Phase { get; set; }
}

internal sealed class AccountAppAttemptsRecord
{
    public required string Handle { get; set; }
    public required string Challenge { get; set; }
    public required string Channel { get; set; }
    public Guid Installation { get; set; }
    public bool SharedDevice { get; set; }
    public bool RequireMfa { get; set; }
    public bool Fresh { get; set; }
    public DateTimeOffset Expires { get; set; }
    public DateTimeOffset? Bound { get; set; }
    public string? Payload { get; set; }
    public string? Code { get; set; }
    public DateTimeOffset? StagedUntil { get; set; }
    public DateTimeOffset? Consumed { get; set; }
}

internal sealed class AccountBindingsRecord
{
    public required string Issuer { get; set; }
    public required string Sid { get; set; }
    public required string Subject { get; set; }
}

internal sealed class AccountEventInboxRecord
{
    public required string Issuer { get; set; }
    public required string EventId { get; set; }
    public long Position { get; set; }
    public required string Digest { get; set; }
    public required string Payload { get; set; }
    public DateTimeOffset Received { get; set; }
    public DateTimeOffset? Applied { get; set; }
}

internal sealed class AccountLogoutInboxRecord
{
    public required string Issuer { get; set; }
    public required string Notice { get; set; }
    public required string Digest { get; set; }
    public DateTimeOffset Received { get; set; }
}

internal sealed class AccountSignalsRecord
{
    public Guid LinkId { get; set; }
    public required string Kind { get; set; }
    public Guid Id { get; set; }
    public int Attempts { get; set; }
    public DateTimeOffset? Due { get; set; }
    public DateTimeOffset? RetryAfter { get; set; }
    public bool Failed { get; set; }
}

internal sealed class AccountTerminationsRecord
{
    public required string Issuer { get; set; }
    public required string Subject { get; set; }
    public required string Sid { get; set; }
    public int Attempts { get; set; }
    public DateTimeOffset? Due { get; set; }
    public bool Failed { get; set; }
    public DateTimeOffset? FinishedAt { get; set; }
}

internal sealed class AccountReviewsRecord
{
    public required string Issuer { get; set; }
    public required string Subject { get; set; }
    public required string CaseId { get; set; }
    public DateTimeOffset Created { get; set; }
    public DateTimeOffset Due { get; set; }
    public string? Status { get; set; }
    public long Revision { get; set; }
    public long Sent { get; set; }
}

internal sealed class AccountJoinAuditRecord
{
    public Guid InvitationId { get; set; }
    public Guid LinkId { get; set; }
    public DateTimeOffset Accepted { get; set; }
}

internal sealed class AccountLeaseRecord
{
    public int Id { get; set; }
    public Guid Holder { get; set; }
    public DateTimeOffset Expires { get; set; }
}

internal sealed class AccountCollisionsRecord
{
    public required string Issuer { get; set; }
    public required string Subject { get; set; }
    public DateTimeOffset ObservedAt { get; set; }
}
