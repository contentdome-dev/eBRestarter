using System.DirectoryServices.AccountManagement;
using Microsoft.Extensions.Logging;
using eBRestarter.Application.AutoLogon.ObjectArchetypes.Enums;
using eBRestarter.Application.AutoLogon.ObjectArchetypes.Exceptions;
using eBRestarter.Application.AutoLogon.Ports.Outbound;
using eBRestarter.Application.Common.BehavioralComponents.Extensions;
using eBRestarter.Application.Common.ObjectArchetypes.Constants;

namespace eBRestarter.Infrastructure.AutoLogon.Adapters.Outbound;

public sealed partial class AdapterWindowsCredentialValidationProvider : IOutboundPortCredentialValidationProvider
{
    private const string CredentialValidationErrorLogMessage = "Credential validation for user {User} in scope {Scope} failed with an unexpected error; treating the credentials as invalid.";
    private const string CredentialValidationRejectedLogMessage = "Credential validation REJECTED for user {User} in scope {Scope}.";
    private const string PrincipalServerDownMessage = "PrincipalServerDown";

    private readonly IOutboundPortActiveDirectoryProvider _adProviderPort;
    private readonly ILogger<AdapterWindowsCredentialValidationProvider> _logger;

    public AdapterWindowsCredentialValidationProvider(
        IOutboundPortActiveDirectoryProvider adProviderPort,
        ILogger<AdapterWindowsCredentialValidationProvider> logger)
    {
        _adProviderPort = adProviderPort;
        _logger = logger;
    }


    public bool ValidateCredentials(string username, string domain, string password)
    {
        ArgumentNullException.ThrowIfNull(username);
        ArgumentNullException.ThrowIfNull(password);

        // For a local account, the dialog says to leave the domain empty.
        bool isLocalAccount = string.IsNullOrWhiteSpace(domain) || string.Equals(domain, Environment.MachineName, StringComparison.OrdinalIgnoreCase);

        DirectoryContextScope contextScope = DirectoryContextScope.Domain;
        if (isLocalAccount)
        {
            contextScope = DirectoryContextScope.Machine;
        }

        try
        {
            bool isValid = _adProviderPort.ValidateCredentials(contextScope, domain, username, password);

            if (!isValid)
            {
                LogCredentialValidationRejected(LogRedaction.MaskIdentifier(username), contextScope);
            }

            return isValid;
        }
        catch (PrincipalServerDownException exception)
        {
            throw new DomainControllerUnreachableException(PrincipalServerDownMessage, exception);
        }
        catch (Exception exception)
        {
            LogCredentialValidationError(exception, LogRedaction.MaskIdentifier(username), contextScope);

            return false;
        }
    }

    [LoggerMessage(EventId = LogEventIds.Security.CredentialValidationRejected, Level = LogLevel.Warning, Message = CredentialValidationRejectedLogMessage)]
    private partial void LogCredentialValidationRejected(string user, DirectoryContextScope scope);

    [LoggerMessage(EventId = LogEventIds.Security.CredentialValidationErrored, Level = LogLevel.Warning, Message = CredentialValidationErrorLogMessage)]
    private partial void LogCredentialValidationError(Exception exception, string user, DirectoryContextScope scope);
}
