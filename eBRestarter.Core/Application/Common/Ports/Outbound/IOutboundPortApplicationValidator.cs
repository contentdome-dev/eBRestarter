using eBRestarter.Core.Application.Common.ObjectArchetypes.DTOs;

namespace eBRestarter.Core.Application.Common.Ports.Outbound;

public interface IOutboundPortApplicationValidator<in T>
{
    ValidationResult Validate(T request);
}
