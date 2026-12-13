using CommunityToolkit.WinUI.Controls;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Provider;

namespace eBRestarter.Desktop.WinUI3.VisualUIComponents.Controls;

/// <summary>
/// Adds the missing <see cref="IInvokeProvider"/> to the peer of the toolkit. Invoking runs the command of the card
/// like a click does; the clickable cards of this app use commands, not click handlers.
/// </summary>
public sealed partial class InvokableSettingsCardAutomationPeer
    : SettingsCardAutomationPeer, IInvokeProvider
{
    public InvokableSettingsCardAutomationPeer(InvokableSettingsCard owner)
        : base(owner)
    {
    }
    public void Invoke()
    {
        if (Owner is SettingsCard { IsClickEnabled: true, IsEnabled: true } card
            && card.Command is { } command
            && command.CanExecute(card.CommandParameter))
        {
            command.Execute(card.CommandParameter);
        }
    }

    protected override object? GetPatternCore(PatternInterface patternInterface)
    {
        if (patternInterface == PatternInterface.Invoke && Owner is SettingsCard { IsClickEnabled: true })
        {
            return this;
        }

        return base.GetPatternCore(patternInterface);
    }
}
