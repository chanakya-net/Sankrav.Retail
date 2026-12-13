using System.Diagnostics.CodeAnalysis;

namespace Sankrav.Retail.Domain.Exceptions;

[ExcludeFromCodeCoverage]
public class DomainException(string message) : Exception(message);
