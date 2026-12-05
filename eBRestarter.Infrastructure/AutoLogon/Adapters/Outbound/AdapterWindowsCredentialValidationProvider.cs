using System.DirectoryServices.AccountManagement;
using Microsoft.Extensions.Logging;
using eBRestarter.Core.Application.AutoLogon.ObjectArchetypes.Enums;
using eBRestarter.Core.Application.AutoLogon.ObjectArchetypes.Exceptions;
using eBRestarter.Core.Application.AutoLogon.Ports.Outbound;
using eBRestarter.Core.Application.Common.BehavioralComponents.Extensions;
using eBRestarter.Core.Application.Common.ObjectArchetypes.Constants;

namespace eBRestarter.Infrastructure.AutoLogon.Adapters.Outbound;

public sealed class AdapterWindowsCredentialValidationProvider(
    IOutboundPortActiveDirectoryProvider adProviderPort,
    ILogger<AdapterWindowsCredentialValidationProvider> logger) : IOutboundPortCredentialValidationProvider
{

    private const string CredentialValidationErrorLogMessage = "Credential validation for user {User} in scope {Scope} failed with an unexpected error; treating the credentials as invalid.";
    private const string CredentialValidationRejectedLogMessage = "Credential validation REJECTED for user {User} in scope {Scope}.";
    private const string PrincipalServerDownMessage = "PrincipalServerDown";


    private readonly IOutboundPortActiveDirectoryProvider _adProviderPort = adProviderPort;
    private readonly ILogger<AdapterWindowsCredentialValidationProvider> _logger = logger;


    public bool ValidateCredentials(string username, string domain, string password)
    {
        ArgumentNullException.ThrowIfNull(username);
        ArgumentNullException.ThrowIfNull(password);

        // For a local account, the dialog says to leave the domain empty.
        var contextScope = string.IsNullOrWhiteSpace(domain) || string.Equals(domain, Environment.MachineName, StringComparison.OrdinalIgnoreCase)
            ? DirectoryContextScope.Machine
            : DirectoryContextScope.Domain;

        try
        {
            bool isValid = _adProviderPort.ValidateCredentials(contextScope, domain, username, password);

            if (!isValid)
            {
                _logger.LogWarning(LogEventIds.Security.CredentialValidationRejected, CredentialValidationRejectedLogMessage, LogRedaction.MaskIdentifier(username), contextScope);
            }

            return isValid;
        }
        catch (PrincipalServerDownException exception)
        {
            throw new DomainControllerUnreachableException(PrincipalServerDownMessage, exception);
        }
        catch (Exception exception)
        {
            _logger.LogWarning(LogEventIds.Security.CredentialValidationErrored, exception, CredentialValidationErrorLogMessage, LogRedaction.MaskIdentifier(username), contextScope);

            return false;
        }
    }
}
