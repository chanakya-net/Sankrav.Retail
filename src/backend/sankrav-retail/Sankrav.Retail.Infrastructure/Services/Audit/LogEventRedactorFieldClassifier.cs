using Sankrav.Retail.Application.Common.Audit;
using Sankrav.Retail.Shared.Web.Logging;

namespace Sankrav.Retail.Infrastructure.Services.Audit;

/// <summary>
/// Runtime field-name classifier backed by <see cref="LogEventRedactor"/> so audit payloads
/// never drift from the shared credential and personal-data rules.
/// </summary>
internal sealed class LogEventRedactorFieldClassifier : IAuditFieldClassifier
{
    public bool IsCredentialName(string? name) =>
        LogEventRedactor.IsCredentialName(name);

    public bool IsPersonalFieldName(string? name) =>
        LogEventRedactor.IsPersonalDataName(name)
        || AuditFieldRedaction.IsPersonalFieldName(name);
}
