using Sankrav.Identity.Contracts;
using Sankrav.Retail.Application.Features.Auth.DTOs;

namespace Sankrav.Retail.Application.Features.Auth.Account;

public sealed record Confirmation(DateTimeOffset Verified, DateTimeOffset Expires, long ContactVersion);

public sealed record Outcome(
    string OutcomeName, AuthResult? Session = null, string? ReturnPage = null, string? ReturnUrl = null)
{
    public Guid? UserId { get; init; }
    public Guid? ShopId { get; init; }

    public static Outcome Restart => new("restart");
    public static Outcome Denied => new("access-denied");
    public static Outcome Unavailable => new("unavailable");
    public static Outcome SecondFactor => new("second-factor-needed");
}

public sealed record AdmissionProof(IdentityResult Account, Confirmation Status)
{
    public bool Strong => Account.Amr.Contains("mfa") && (Account.Amr.Contains("totp") || Account.Amr.Contains("recovery"));
    public string Name
    {
        get
        {
            var name = string.IsNullOrWhiteSpace(Account.Name) ? Account.Email! : Account.Name;
            return name[..Math.Min(name.Length, 160)];
        }
    }

    public bool Current(DateTimeOffset now) =>
        Status.Expires > now && Status.Verified > now.AddSeconds(-300) && Account.Exp > now.ToUnixTimeSeconds();

    public override string ToString() => nameof(AdmissionProof);
}

public sealed record CheckedAccount(AdmissionProof? Proof, Outcome? Refusal);

public sealed record Destination(
    string Page, string Channel = "web", Guid? Installation = null, InvitationEvidence? Invite = null, bool GuideFirstShop = false);
