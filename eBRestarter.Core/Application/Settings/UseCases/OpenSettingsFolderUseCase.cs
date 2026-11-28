using eBRestarter.Core.Application.Platform.Ports.Outbound;

namespace eBRestarter.Core.Application.Settings.UseCases;

public sealed class OpenSettingsFolderUseCase(IOutboundPortOsAppPathProvider storagePaths, IOutboundPortOsProcessControl processControl)
{
    private readonly IOutboundPortOsAppPathProvider _storagePaths = storagePaths;
    private readonly IOutboundPortOsProcessControl _processControl = processControl;

    public void Execute() => _processControl.OpenDirectoryInFileBrowser(_storagePaths.RetrieveAppDataPath());
}
