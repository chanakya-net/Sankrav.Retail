using Sankrav.Retail.Domain.Common;
using Sankrav.Retail.Domain.Events;

namespace Sankrav.Retail.Domain.Entities;

public sealed class User : BaseEntity
{
    private const string DefaultLanguage = "en-IN";
    private static readonly HashSet<string> SupportedLanguages =
    [
        "en-IN",
        "hi-IN",
        "ta-IN",
        "te-IN",
        "bn-IN",
        "ml-IN",
    ];

    public string? Email { get; private set; }
    public string? PhoneNumber { get; private set; }
    public string FirstName { get; private set; } = string.Empty;
    public string LastName { get; private set; } = string.Empty;
    public string Language { get; private set; } = DefaultLanguage;
    /// <summary>
    /// Business history: true once the account has held any shop membership, and never false again,
    /// even after every membership is removed. Only <see cref="AddShopMembership"/> sets it. Such an
    /// account cannot be recovered by proving a recycled phone number or a re-registered address.
    /// </summary>
    public bool RequiresOperatorRecovery { get; private set; }
    public bool CentrallyBlocked { get; private set; }
    public long BlockPosition { get; private set; }
    public long MinimumRevision { get; private set; }
    public long SecurityVersion { get; private set; }
    public bool IsEmailVerified { get; private set; }

    public bool IsLoginEnabled { get; private set; } = true;

    private readonly List<ShopMembership> _shopMemberships = [];
    public IReadOnlyList<ShopMembership> ShopMemberships => _shopMemberships.AsReadOnly();

    private User() { }

    public static User FromAccount(string email, string name)
    {
        var user = new User();
        user.ProjectAccount(email, name);
        user.AddDomainEvent(new UserRegisteredEvent(user.Id, user.Email));
        return user;
    }

    public void ProjectAccount(string email, string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(email);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        var normalized = email.Trim().ToLowerInvariant();
        if (Email != null && Email != normalized)
        {
            InvalidateSessions();
        }

        Email = normalized;
        IsEmailVerified = true;
        var parts = name.Trim().Split(' ', 2, StringSplitOptions.TrimEntries);
        FirstName = parts[0][..Math.Min(100, parts[0].Length)];
        LastName = parts.Length == 2 ? parts[1][..Math.Min(100, parts[1].Length)] : string.Empty;
    }

    public void InvalidateSessions() => SecurityVersion++;

#pragma warning disable CA1062 // An explicit null guard on membership would change exception behavior.
    /// <summary>Every new membership is added through here, so it also records business history.</summary>
    public void AddShopMembership(ShopMembership membership)
    {
        RequiresOperatorRecovery = true;
        membership.AttachUser(this);
        _shopMemberships.Add(membership);
    }
#pragma warning restore CA1062

    public void SetLoginEnabled(bool isLoginEnabled)
    {
        if (IsLoginEnabled != isLoginEnabled)
        {
            SecurityVersion++;
        }

        IsLoginEnabled = isLoginEnabled;
    }

    public void SetLanguage(string? language)
    {
        if (string.IsNullOrWhiteSpace(language))
        {
            Language = DefaultLanguage;
            return;
        }

        var normalizedLanguage = language.Trim();
        Language = SupportedLanguages.Contains(normalizedLanguage)
            ? normalizedLanguage
            : DefaultLanguage;
    }
}
