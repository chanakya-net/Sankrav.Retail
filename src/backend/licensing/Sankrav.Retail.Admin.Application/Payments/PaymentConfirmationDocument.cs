namespace Sankrav.Retail.Admin.Application.Payments;

public sealed record PaymentConfirmationDocument(byte[] Content, string? Reference);
