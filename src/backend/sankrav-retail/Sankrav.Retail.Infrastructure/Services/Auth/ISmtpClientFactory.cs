namespace Sankrav.Retail.Infrastructure.Services.Auth;

internal interface ISmtpClientFactory
{
    ISmtpClient Create();
}
