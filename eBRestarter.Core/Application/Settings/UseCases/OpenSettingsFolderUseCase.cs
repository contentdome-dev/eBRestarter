using eBRestarter.Application.Platform.Ports.Outbound;

namespace eBRestarter.Application.Settings.UseCases;

public sealed class OpenSettingsFolderUseCase
{
    private readonly IOutboundPortOsAppPathProvider _storagePaths;
    private readonly IOutboundPortOsProcessControl _processControl;

    public OpenSettingsFolderUseCase(IOutboundPortOsAppPathProvider storagePaths, IOutboundPortOsProcessControl processControl)
    {
        _storagePaths = storagePaths;
        _processControl = processControl;
    }

    public void Execute()
    {
        _processControl.OpenDirectoryInFileBrowser(_storagePaths.RetrieveAppDataPath());
    }
}
