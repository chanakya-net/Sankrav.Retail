namespace Sankrav.Retail.Domain.ReadModels;

/// <summary>What a customer picker shows for one match; the account itself is read by id.</summary>
public sealed record CustomerSearchMatch(Guid CustomerId, string Name, string PhoneNumber);
