using Sankrav.Retail.Domain.Enums;

namespace Sankrav.Retail.Application.Features.Customers.Commands;

/// <summary>The customer details that adding and editing a customer both validate the same way.</summary>
public interface ICustomerDetailsCommand
{
    string Name { get; }

    string PhoneNumber { get; }

    string? Address { get; }

    decimal CreditLimit { get; }

    CreditPolicyMode CreditPolicyMode { get; }

    int? CreditTermsDays { get; }

    CustomerRegistrationType? RegistrationType { get; }

    string? Gstin { get; }

    string? StateCode { get; }

    string? Uin { get; }
}
