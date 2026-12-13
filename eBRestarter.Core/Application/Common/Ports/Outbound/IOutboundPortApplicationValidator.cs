using eBRestarter.Application.Common.ObjectArchetypes.DTOs;

namespace eBRestarter.Application.Common.Ports.Outbound;

public interface IOutboundPortApplicationValidator<in T>
{
    ValidationResult Validate(T request);
}
