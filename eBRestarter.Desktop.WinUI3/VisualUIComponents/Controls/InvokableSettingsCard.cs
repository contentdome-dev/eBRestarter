using CommunityToolkit.WinUI.Controls;
using Microsoft.UI.Xaml.Automation.Peers;

namespace eBRestarter.Desktop.WinUI3.VisualUIComponents.Controls;

/// <summary>
/// Clickable <see cref="SettingsCard"/> that screen readers and UI Automation can activate. The peer of the toolkit
/// offers the Invoke pattern for clickable cards but does not implement it, so invoking failed with E_NOINTERFACE.
/// </summary>
public sealed partial class InvokableSettingsCard : SettingsCard
{
    protected override AutomationPeer OnCreateAutomationPeer()
    {
        return new InvokableSettingsCardAutomationPeer(this);
    }
}
