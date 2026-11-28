using System.Collections.Generic;
using eBRestarter.Presentation.ObjectArchetypes.DTOs.Presentation;

namespace eBRestarter.Presentation.BehavioralComponents.Providers.Interfaces;

public interface IIconCreditProvider
{
    List<IconCredit> GetIconCredits();
}
