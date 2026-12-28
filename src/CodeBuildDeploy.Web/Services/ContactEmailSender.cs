using System;
using System.Threading;
using System.Threading.Tasks;
using Azure;
using Azure.Communication.Email;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace CodeBuildDeploy.Services;

public sealed class ContactEmailSender(IConfiguration configuration, ILogger<ContactEmailSender> logger)
{
    public const string ContactAddress = "mark@codebuilddeploy.com";

    public async Task<bool> SendAsync(string name, string replyTo, string message, CancellationToken cancellationToken)
    {
        var connectionString = configuration["EmailSettings:ConnectionString"];
        var senderAddress = configuration["EmailSettings:SenderAddress"];
        if (string.IsNullOrWhiteSpace(connectionString) || string.IsNullOrWhiteSpace(senderAddress))
        {
            logger.LogWarning("Contact email requires EmailSettings connection string and sender address.");
            return false;
        }

        try
        {
            var content = new EmailContent("CodeBuildDeploy contact enquiry")
            {
                PlainText = $"Name: {name}\nEmail: {replyTo}\n\n{message}"
            };
            var email = new EmailMessage(senderAddress, ContactAddress, content);
            email.ReplyTo.Add(new EmailAddress(replyTo));

            var client = new EmailClient(connectionString);
            var send = await client.SendAsync(WaitUntil.Completed, email, cancellationToken);
            if (send.Value.Status == EmailSendStatus.Succeeded)
                return true;

            logger.LogWarning("Contact email send finished with status {Status}.", send.Value.Status);
        }
        catch (RequestFailedException exception)
        {
            logger.LogWarning("Contact email send failed with HTTP {Status} ({ErrorCode}).", exception.Status, exception.ErrorCode);
        }
        catch (ArgumentException)
        {
            logger.LogWarning("Contact email send rejected an address or the email connection configuration.");
        }

        return false;
    }
}
