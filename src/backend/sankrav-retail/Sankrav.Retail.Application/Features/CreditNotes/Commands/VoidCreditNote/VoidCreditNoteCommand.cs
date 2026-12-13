using Sankrav.Retail.Application.Common.Security;
namespace Sankrav.Retail.Application.Features.CreditNotes.Commands.VoidCreditNote;

public sealed record VoidCreditNoteCommand(
    Guid ActorUserId,
    Guid ActiveShopId,
    string Code,
    string Reason,
    SessionClaims? Session);
