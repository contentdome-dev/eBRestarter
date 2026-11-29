# eBRestarter

**A robust, automated orchestration tool for the eBesucher Surfbar, built with Hexagonal (Ports and Adapters) Architecture, DDD principles, and WinUI 3.**

![eBRestarter Main Window](assets/hero_image.png)

## Overview

eBRestarter is a desktop application designed to ensure continuous, stable operation of the eBesucher Surfbar by automating browser restarts, managing system resources, and clearing cache/cookies. 

This project was built to demonstrate professional-level competency in modern C# development, showcasing **Clean Architecture**, **Domain-Driven Design (DDD)**, and **SOLID principles** within a Windows desktop environment.

## Architecture principles

The solution follows **Ports and Adapters (Hexagonal Architecture)**. The dependency direction is enforced by project references and by architecture tests, not by naming conventions.

```mermaid
graph LR
    subgraph Desktop [eBRestarter.Desktop.WinUI3 - composition root and views]
        Views[XAML views, converters]
        UiServices[UI services: dialogs, navigation, dispatcher, localization]
    end

    subgraph Presentation [eBRestarter.Presentation - no WinUI dependency]
        ViewModels[ViewModels]
        UiContracts[UI service contracts]
    end

    subgraph Core [eBRestarter.Core]
        subgraph Application [Application]
            InboundPorts[Inbound ports]
            UseCases[Use cases and application services]
            OutboundPorts[Outbound ports]
        end
        Domain[Domain: settings records, policies, schedule rules]
    end

    subgraph Infrastructure [eBRestarter.Infrastructure - outbound adapters]
        Adapters[Browsers, Windows, settings file, eBesucher API, GitHub update]
    end

    Views --> ViewModels
    UiServices -. implements .-> UiContracts
    ViewModels --> InboundPorts
    ViewModels --> UseCases
    UseCases -. services implement .-> InboundPorts
    UseCases --> Domain
    UseCases --> OutboundPorts
    Adapters -. implements .-> OutboundPorts
```

| Project | Responsibility |
|---|---|
| `eBRestarter.Core/Domain` | Immutable settings snapshots (`AppConfig`, `BrowserSettings`, `ComputerRestartSettings`, `GeneralSettings`) and domain rules (username policy, cleanup schedule). No dependencies. |
| `eBRestarter.Core/Application` | Use cases and application services (restarter cycle, cleanup, computer restart, API account, browser catalog, settings store). The ViewModels reach the services through inbound ports (`IInboundPort*`) and inject the use cases directly; everything the application needs from outside goes through outbound ports (`IOutboundPort*`). No OS access. |
| `eBRestarter.Infrastructure` | Adapters for the outbound ports: browsers, processes, registry, file system, settings file, eBesucher API, GitHub update, FluentValidation. Also the DI registrations of core and infrastructure. |
| `eBRestarter.Presentation` | ViewModels and the contracts of the UI services (`IDialogService`, `IUiDispatcher`, `ILocalizationProvider` ...). Targets plain `net11.0` without WinUI, so ViewModels are unit-testable. |
| `eBRestarter.Desktop.WinUI3` | XAML views and the WinUI implementations of the UI services. `App.xaml.cs` and `BehavioralComponents/Extensions/DependencyInjection/` form the composition root, the only place that references the infrastructure. |

### Folder structure: feature slices with classification

The structure combines two axes:

- **Feature slices on top** (`Api`, `AutoLogon`, `Browsers`, `Cleanup`, `ComputerRestart`, `RestartCycle`, `Settings`, `SystemInfo`, `Update`, plus `Platform` for OS abstractions shared by several features and `Common` for cross-cutting concerns). Everything that belongs to a feature lives in one folder per layer, for example `Core/Application/Browsers` and `Infrastructure/Browsers`.
- **Classification below**, using the same vocabulary in every slice:

| Layer | Classification folders inside a feature slice |
|---|---|
| Domain (no slices) | `ValueObjects`, `Services`, `Policies`, `Validators` |
| Application | `UseCases`, `Ports/Inbound`, `Ports/Outbound`, `BehavioralComponents/{Services,Handlers,Providers,Extensions}`, `ObjectArchetypes/{DTOs,Enums,Models,Constants}`, `Attributes` |
| Infrastructure | `Adapters/Outbound`, `BehavioralComponents/{Clients,Services,Serialization,Validators,Wrappers,...}`, `ObjectArchetypes/{DTOs,Enums,Models,Constants}` |
| Presentation | `UIStateComponents/ViewModels/{Pages,Dialogs,Components}`, `BehavioralComponents/{Services,Handlers,Providers}/Interfaces`, `ObjectArchetypes/{DTOs,Enums,Models,Constants}` |
| Desktop.WinUI3 | `VisualUIComponents/{Pages,Dialogs,Controls,Windows,Converters}`, `BehavioralComponents/{Services,Handlers,Providers,Helpers,Wrappers,Behaviors,Extensions}` |

Example: `Core/Application/Browsers/Ports/Outbound/IOutboundPortBrowser.cs` is implemented by `Infrastructure/Browsers/Adapters/Outbound/AdapterChromeBrowserWrapper.cs`; `Core/Application/Cleanup/UseCases/DeleteBrowserContentUseCase.cs` returns `Cleanup/ObjectArchetypes/DTOs/DeleteBrowserContentResult`.

### Naming and classification rules

| Kind | Name | Location | Meaning |
|---|---|---|---|
| Inbound port | `IInboundPort*` | `<Feature>.Ports.Inbound` | Entry point of the core, implemented by the application itself and used by the ViewModels. |
| Outbound port | `IOutboundPort*` | `<Feature>.Ports.Outbound` | Something the core needs from outside, implemented by an adapter. |
| Adapter | `Adapter*` | `<Feature>.Adapters.Outbound` (Infrastructure) | Implements one or more outbound ports. |
| Use case | `*UseCase` | `<Feature>.UseCases` | One user-facing operation. |
| ViewModel | `ViewModel*` | `UIStateComponents.ViewModels` | Derives from `ObservableObject`. |
| Behavioral component | `*Service`, `*Handler`, `*Provider`, `*Helper`, `*Wrapper` | `*.BehavioralComponents.Services`, `.Handlers`, `.Providers`, `.Helpers`, `.Wrappers` | A class is named after the kind of its folder. Interfaces are named after the capability they offer (e.g. `IUiDispatcher`, `IProcess`). |
| Object archetype | any | `*.ObjectArchetypes.*` | Data only (DTOs, enums, models, constants); never depends on use cases, ports, services or adapters. |

These rules are not only conventions: `ArchitectureTests/ClassificationRuleTests.cs` checks them on the compiled assemblies. An interface the infrastructure implements must be named `IOutboundPort*`, an `IInboundPort*` must be implemented by the application, every class implementing an outbound port must be an `Adapter*` in `Adapters/Outbound`, use cases must live in `UseCases`, classes in `BehavioralComponents/Services`, `Handlers`, `Providers`, `Helpers` and `Wrappers` must end with `Service`, `Handler`, `Provider`, `Helper` or `Wrapper`, object archetypes must not depend on behavior, and the domain value objects must be immutable. The WinUI assembly of the desktop project cannot be loaded into the test process, so the naming rule for its behavioral components and the composition-root rule are checked on its sources (`ArchitectureTests/DesktopSources.cs`).

### Key decisions

1. **Dedicated browser profile.** eBRestarter starts every browser with its own profile (`--user-data-dir` for Chromium, `-profile` for Firefox) below `%LocalAppData%\Skylar\eBRestarter\BrowserProfiles`. Closing, the running check and the cache/cookie cleanup only affect processes and folders of that profile (processes are identified by their command line). The user's own browser windows and personal profiles are never touched. The browser is first asked to close its window; it is terminated only if it is still running after a grace period.
2. **One owner for the settings.** `IInboundPortSettingsStore` holds the current immutable `AppConfig`. Every change goes through `Update(config => config with { ... })`, which applies the change to the latest snapshot while holding a lock, so concurrent changes (UI and background cycle) cannot overwrite each other. `Changed` notifies the UI; ViewModels no longer exchange messages to keep each other in sync.
3. **Crash-safe settings file.** The JSON file is written to a temporary file, flushed and swapped in with `File.Replace`, keeping the previous version as `.bak`. A corrupted file falls back to the backup, then to the defaults, and is kept as `.corrupt-<timestamp>` for analysis. The API key is encrypted with DPAPI by a repository decorator.
4. **No UI text in the core.** Use cases report states and reasons (`RestarterCycleProgress` with `CycleNotice`, `CleanupStage`, `CleanupFailureReason`, `ApiCredentialsCheck`); the ViewModels turn them into localized text. Details of failures go to the log.
5. **Typed results.** Use cases return C# 15 unions or small result records instead of throwing for expected outcomes (for example `DeleteBrowserContentResult`, `ConfigureAutoLogonResult`).
6. **Explicit composition.** Validators and JSON contexts are registered or generated explicitly instead of being discovered through reflection. Trimming stays off for the published app because WMI, COM interop, RestSharp and Serilog are not trim-compatible.

<!-- architecture-atlas:start -->
## Architecture

> Generated by ArchitectureAtlas from the source code – do not edit by hand.

**Hexagonal architecture** · 5 projects excluding tests · 20 use cases · 33 outbound ports · 53 adapters · Rules satisfied

### System context

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/architecture/system-context-dark.svg">
  <img alt="System context of eBRestarter: who uses eBRestarter and which external systems it talks to" src="docs/architecture/system-context-light.svg">
</picture>

| External system | Purpose | Connection | Hosts | Adapter |
|---|---|---|---|---|
| eBesucher | Account, earnings and Surfbar API | HTTPS, REST | `www.ebesucher.de` | `AdapterEVisitorApiAuthenticationProvider`, `AdapterEVisitorApiProvider` |
| GitHub Releases | Check for new eBRestarter versions | HTTPS, REST | `api.github.com` | `AdapterGitHubUpdateService` |
| Browser vendors | Installers of Chrome, Edge, Firefox, Brave and Vivaldi | HTTPS | – | `AdapterHttpClientDownloadHandler` |
| Windows DPAPI | Local encryption of the API key, no network connection | Data Protection API | – | `AdapterWindowsEncryptionUtility` |

### Hexagon

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/architecture/hexagon-dark.svg">
  <img alt="Hexagon of eBRestarter: inbound adapters, application, domain, ports and outbound adapters" src="docs/architecture/hexagon-light.svg">
</picture>

### Ports & adapters by feature

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/architecture/features-dark.svg">
  <img alt="Ports and adapters of eBRestarter by feature" src="docs/architecture/features-light.svg">
</picture>

<details>
<summary><b>Use Cases</b> (20)</summary>

| Feature | Use Case | Outbound ports | Called from |
|---|---|---|---|
| AutoLogon | [`ConfigureAutoLogonUseCase`](eBRestarter.Core/Application/AutoLogon/UseCases/ConfigureAutoLogonUseCase.cs#L10) | `IOutboundPortApplicationLogger`, `IOutboundPortApplicationValidator`, `IOutboundPortCredentialValidationProvider`, `IOutboundPortOsAutoLogonRepository` +1 more | `ViewModelOptionsGeneral` |
| Browsers | [`BrowserCatalogService`](eBRestarter.Core/Application/Browsers/BehavioralComponents/Services/BrowserCatalogService.cs#L10) | `IOutboundPortBrowserDiscoveryProvider`, `IOutboundPortBrowserFactory` | `ViewModelBrowserAddonStatus`, `ViewModelBrowserItem`, `ViewModelDeleteBrowserContent`, `ViewModelInstallAddOn` +3 more |
| Browsers | [`DownloadBrowserUseCase`](eBRestarter.Core/Application/Browsers/UseCases/DownloadBrowserUseCase.cs#L12) | `IOutboundPortApplicationLogger`, `IOutboundPortExecutableSignatureVerifier`, `IOutboundPortFileSystem`, `IOutboundPortHttpDownload` +2 more | `ViewModelBrowserItem`, `ViewModelInstalledBrowsers` |
| Browsers | [`TabRestarterExtensionService`](eBRestarter.Core/Application/Browsers/BehavioralComponents/Services/TabRestarterExtensionService.cs#L11) | `IOutboundPortBrowserExtensionDeployment`, `IOutboundPortBrowserExtensionPathProvider`, `IOutboundPortFileSystem`, `IOutboundPortOsProcessControl` +1 more | `ViewModelOptionsExtension` |
| Browsers | [`ToggleEdgeStartupBoostUseCase`](eBRestarter.Core/Application/Browsers/UseCases/ToggleEdgeStartupBoostUseCase.cs#L11) | `IOutboundPortApplicationLogger`, `IOutboundPortBrowserConfigRepository`, `IOutboundPortBrowserFactory`, `IOutboundPortSystemInfoProvider` | `ViewModelTurnOffEdgeStartupBoost` |
| Cleanup | [`DeleteBrowserContentUseCase`](eBRestarter.Core/Application/Cleanup/UseCases/DeleteBrowserContentUseCase.cs#L14) | `IOutboundPortApplicationLogger`, `IOutboundPortApplicationValidator`, `IOutboundPortBrowserFactory`, `IOutboundPortFileDeletion` | `ViewModelDeleteBrowserContent` |
| Cleanup | [`InitializeBrowserCleanupUseCase`](eBRestarter.Core/Application/Cleanup/UseCases/InitializeBrowserCleanupUseCase.cs#L8) | – | `App` |
| Cleanup | [`ScheduleBrowserCleanupUseCase`](eBRestarter.Core/Application/Cleanup/UseCases/ScheduleBrowserCleanupUseCase.cs#L9) | – | `ViewModelRestarterProperties` |
| ComputerRestart | [`ComputerRestartService`](eBRestarter.Core/Application/ComputerRestart/BehavioralComponents/Services/ComputerRestartService.cs#L13) | `IOutboundPortApplicationLifetime`, `IOutboundPortApplicationLogger`, `IOutboundPortOsProcessControl` | `App` |
| ComputerRestart | [`ScheduleComputerRestartUseCase`](eBRestarter.Core/Application/ComputerRestart/UseCases/ScheduleComputerRestartUseCase.cs#L9) | – | `ViewModelOptionsGeneral` |
| RestartCycle | [`RestartTaskDisplayStateHandler`](eBRestarter.Core/Application/RestartCycle/BehavioralComponents/Handlers/RestartTaskDisplayStateHandler.cs#L8) | – | `ViewModelRestartTask` |
| RestartCycle | [`RestarterCycleService`](eBRestarter.Core/Application/RestartCycle/BehavioralComponents/Services/RestarterCycleService.cs#L18) | `IOutboundPortApplicationLogger`, `IOutboundPortApplicationValidator`, `IOutboundPortBrowser`, `IOutboundPortBrowserFactory` | `ViewModelRestartTask` |
| Settings | [`OpenSettingsFolderUseCase`](eBRestarter.Core/Application/Settings/UseCases/OpenSettingsFolderUseCase.cs#L5) | `IOutboundPortOsAppPathProvider`, `IOutboundPortOsProcessControl` | `ViewModelOptionsGeneral` |
| Settings | [`SettingsStoreService`](eBRestarter.Core/Application/Settings/BehavioralComponents/Services/SettingsStoreService.cs#L7) | `IOutboundPortEVisitorConfigRepository` | `ViewModelDeleteBrowserContent`, `ViewModelGeneralOverview`, `ViewModelInstalledBrowsers`, `ViewModelOptionsApi` +3 more |
| Settings | [`StartupConfigProvider`](eBRestarter.Core/Application/Settings/BehavioralComponents/Providers/StartupConfigProvider.cs#L6) | – | `App` |
| Settings | [`ToggleAppAutoStartUseCase`](eBRestarter.Core/Application/Settings/UseCases/ToggleAppAutoStartUseCase.cs#L6) | `IOutboundPortAutoStartRepository` | `ViewModelOptionsGeneral` |
| Shared | [`EVisitorAccountService`](eBRestarter.Core/Application/Api/BehavioralComponents/Services/EVisitorAccountService.cs#L11) | `IOutboundPortApiAuthenticationProvider`, `IOutboundPortEVisitorApiProvider`, `IOutboundPortFileSystem` | `ViewModelActivateApi`, `ViewModelGeneralOverview`, `ViewModelOptionsApi` |
| SystemInfo | [`NetworkInfoProvider`](eBRestarter.Core/Application/SystemInfo/BehavioralComponents/Providers/NetworkInfoProvider.cs#L10) | `IOutboundPortNetworkProvider` | `ViewModelNetworkTraffic` |
| SystemInfo | [`SystemInformationProvider`](eBRestarter.Core/Application/SystemInfo/BehavioralComponents/Providers/SystemInformationProvider.cs#L9) | `IOutboundPortHardwareInfoProvider`, `IOutboundPortOsEditionProvider`, `IOutboundPortSystemInfoProvider` | `ViewModelInfocenter` |
| Update | [`ManageApplicationUpdatesUseCase`](eBRestarter.Core/Application/Update/UseCases/ManageApplicationUpdatesUseCase.cs#L9) | `IOutboundPortAppVersionInfoProvider`, `IOutboundPortUpdate` | `ViewModelAbout`, `ViewModelUpdateCheck` |

</details>

<details>
<summary><b>Personal data</b> (9)</summary>

9 types with personal data, processed by 6 use cases.

| Type | Fields | Use Cases | Stored in | Possible recipients |
|---|---|---|---|---|
| [`ApiCredentials`](eBRestarter.Core/Application/Api/ObjectArchetypes/DTOs/ApiCredentials.cs#L3) | Name: `Username` | `EVisitorAccountService` | – | eBesucher |
| [`ApiRequest`](eBRestarter.Infrastructure/Api/ObjectArchetypes/Models/ApiRequest.cs#L5) | Name: `Username`; Credentials: `Password` | `EVisitorAccountService`, `ManageApplicationUpdatesUseCase` | – | eBesucher, GitHub Releases |
| [`AppConfig`](eBRestarter.Core/Domain/ValueObjects/AppConfig.cs#L10) – eBesucher user name of the surf account, stored in the settings file | Name: `Username` | `RestarterCycleService`, `SettingsStoreService` | – | – |
| [`AutoLogonCredentials`](eBRestarter.Core/Application/AutoLogon/ObjectArchetypes/DTOs/AutoLogonCredentials.cs#L3) | Name: `Username`; Credentials: `Password` | – | – | – |
| [`ConfigureAutoLogonRequest`](eBRestarter.Core/Application/AutoLogon/ObjectArchetypes/DTOs/ConfigureAutoLogonRequest.cs#L3) | Name: `Username`; Credentials: `Password` | `ConfigureAutoLogonUseCase` | – | – |
| [`GeneralSettings`](eBRestarter.Core/Domain/ValueObjects/GeneralSettings.cs#L8) – eBesucher API user name and API key, stored in the settings file (key encrypted with DPAPI) | – | `SettingsStoreService` | – | – |
| [`IpInfoData`](eBRestarter.Core/Application/Api/ObjectArchetypes/DTOs/IpInfoData.cs#L3) | Network data: `IpAddress` | `EVisitorAccountService` | – | eBesucher |
| [`ManageRestarterCycleRequest`](eBRestarter.Core/Application/RestartCycle/ObjectArchetypes/DTOs/ManageRestarterCycleRequest.cs#L5) | Name: `Username` | `RestarterCycleService` | – | – |
| [`RestartTaskDisplayState`](eBRestarter.Core/Application/RestartCycle/ObjectArchetypes/DTOs/RestartTaskDisplayState.cs#L6) | Name: `Username` | `RestartTaskDisplayStateHandler` | – | – |

Detected from field names (`Email`, `PhoneNumber`, `UserId` …) and base types (`IdentityUser`), extended by `personalData` in the configuration. Possible recipients are the systems behind the adapters using the type and behind the outbound ports of the use cases processing it. A basis for a record of processing activities, not a legal assessment.

</details>

<details>
<summary><b>Ports & adapters</b> (43)</summary>

| Port | Direction | Feature | Adapter | External system |
|---|---|---|---|---|
| [`IInboundPortBrowserCatalog`](eBRestarter.Core/Application/Browsers/Ports/Inbound/IInboundPortBrowserCatalog.cs#L10) | Inbound | Browsers | `BrowserCatalogService` | – |
| [`IInboundPortTabRestarterExtensionService`](eBRestarter.Core/Application/Browsers/Ports/Inbound/IInboundPortTabRestarterExtensionService.cs#L9) | Inbound | Browsers | `TabRestarterExtensionService` | – |
| [`IInboundPortComputerRestartService`](eBRestarter.Core/Application/ComputerRestart/Ports/Inbound/IInboundPortComputerRestartService.cs#L6) | Inbound | ComputerRestart | `ComputerRestartService` | – |
| [`IInboundPortRestartTaskDisplayStateHandler`](eBRestarter.Core/Application/RestartCycle/Ports/Inbound/IInboundPortRestartTaskDisplayStateHandler.cs#L5) | Inbound | RestartCycle | `RestartTaskDisplayStateHandler` | – |
| [`IInboundPortRestarterCycleService`](eBRestarter.Core/Application/RestartCycle/Ports/Inbound/IInboundPortRestarterCycleService.cs#L9) | Inbound | RestartCycle | `RestarterCycleService` | – |
| [`IInboundPortSettingsStore`](eBRestarter.Core/Application/Settings/Ports/Inbound/IInboundPortSettingsStore.cs#L13) | Inbound | Settings | `SettingsStoreService` | – |
| [`IInboundPortStartupConfigProvider`](eBRestarter.Core/Application/Settings/Ports/Inbound/IInboundPortStartupConfigProvider.cs#L5) | Inbound | Settings | `StartupConfigProvider` | – |
| [`IInboundPortEVisitorAccountService`](eBRestarter.Core/Application/Api/Ports/Inbound/IInboundPortEVisitorAccountService.cs#L9) | Inbound | Shared | `EVisitorAccountService` | – |
| [`IInboundPortNetworkInfoProvider`](eBRestarter.Core/Application/SystemInfo/Ports/Inbound/IInboundPortNetworkInfoProvider.cs#L5) | Inbound | SystemInfo | `NetworkInfoProvider` | – |
| [`IInboundPortSystemInformationProvider`](eBRestarter.Core/Application/SystemInfo/Ports/Inbound/IInboundPortSystemInformationProvider.cs#L6) | Inbound | SystemInfo | `SystemInformationProvider` | – |
| [`IOutboundPortActiveDirectoryProvider`](eBRestarter.Core/Application/AutoLogon/Ports/Outbound/IOutboundPortActiveDirectoryProvider.cs#L5) | Outbound | AutoLogon | `AdapterWindowsActiveDirectoryProvider` | – |
| [`IOutboundPortCredentialValidationProvider`](eBRestarter.Core/Application/AutoLogon/Ports/Outbound/IOutboundPortCredentialValidationProvider.cs#L3) | Outbound | AutoLogon | `AdapterWindowsCredentialValidationProvider` | – |
| [`IOutboundPortOsAutoLogonRepository`](eBRestarter.Core/Application/AutoLogon/Ports/Outbound/IOutboundPortOsAutoLogonRepository.cs#L3) | Outbound | AutoLogon | `AdapterWindowsAutoLogonRepository` | Windows Registry, Operating system |
| [`IOutboundPortBrowserConfigRepository`](eBRestarter.Core/Application/Browsers/Ports/Outbound/IOutboundPortBrowserConfigRepository.cs#L3) | Outbound | Browsers | `AdapterWindowsStartupRepository` | – |
| [`IOutboundPortBrowserDiscoveryProvider`](eBRestarter.Core/Application/Browsers/Ports/Outbound/IOutboundPortBrowserDiscoveryProvider.cs#L5) | Outbound | Browsers | `AdapterWindowsBrowserDiscoveryProvider` | – |
| [`IOutboundPortBrowserExtensionDeployment`](eBRestarter.Core/Application/Browsers/Ports/Outbound/IOutboundPortBrowserExtensionDeployment.cs#L3) | Outbound | Browsers | `AdapterWindowsBrowserExtensionDeploymentProvider` | File system |
| [`IOutboundPortBrowserExtensionPathProvider`](eBRestarter.Core/Application/Browsers/Ports/Outbound/IOutboundPortBrowserExtensionPathProvider.cs#L3) | Outbound | Browsers | `AdapterWindowsBrowserExtensionDeploymentProvider` | File system |
| [`IOutboundPortBrowserFactory`](eBRestarter.Core/Application/Browsers/Ports/Outbound/IOutboundPortBrowserFactory.cs#L5) | Outbound | Browsers | `AdapterBrowserFactory` | – |
| [`IOutboundPortExecutableSignatureVerifier`](eBRestarter.Core/Application/Platform/Ports/Outbound/IOutboundPortExecutableSignatureVerifier.cs#L3) | Outbound | Browsers | `AdapterWindowsAuthenticodeVerifier` | Operating system |
| [`IOutboundPortFileSystem`](eBRestarter.Core/Application/Platform/Ports/Outbound/IOutboundPortFileSystem.cs#L3) | Outbound | Browsers | `AdapterWindowsFileSystem` | File system |
| [`IOutboundPortHttpDownload`](eBRestarter.Core/Application/Platform/Ports/Outbound/IOutboundPortHttpDownload.cs#L5) | Outbound | Browsers | `AdapterHttpClientDownloadHandler` | HTTP / web APIs, File system |
| [`IOutboundPortTabRestarterConfigRepository`](eBRestarter.Core/Application/Browsers/Ports/Outbound/IOutboundPortTabRestarterConfigRepository.cs#L8) | Outbound | Browsers | `AdapterTabRestarterConfigRepository` | – |
| [`IOutboundPortFileDeletion`](eBRestarter.Core/Application/Cleanup/Ports/Outbound/IOutboundPortFileDeletion.cs#L3) | Outbound | Cleanup | `AdapterWindowsFileDeletionService` | File system |
| [`IOutboundPortApplicationLifetime`](eBRestarter.Core/Application/Platform/Ports/Outbound/IOutboundPortApplicationLifetime.cs#L3) | Outbound | ComputerRestart | `AdapterWindowsApplicationLifetimeHandler` | – |
| [`IOutboundPortBrowser`](eBRestarter.Core/Application/Browsers/Ports/Outbound/IOutboundPortBrowser.cs#L13) | Outbound | RestartCycle | `AdapterBraveBrowserWrapper`, `AdapterChromeBrowserWrapper`, `AdapterEdgeBrowserWrapper`, `AdapterFirefoxBrowserWrapper` +1 more | – |
| [`IOutboundPortAutoStartRepository`](eBRestarter.Core/Application/Settings/Ports/Outbound/IOutboundPortAutoStartRepository.cs#L3) | Outbound | Settings | `AdapterWindowsStartupRepository` | – |
| [`IOutboundPortEVisitorConfigRepository`](eBRestarter.Core/Application/Settings/Ports/Outbound/IOutboundPortEVisitorConfigRepository.cs#L11) | Outbound | Settings | `AdapterEVRestarterConfigRepository`, `AdapterEncryptedEVisitorConfigRepositoryDecorator` | – |
| [`IOutboundPortApiAuthenticationProvider`](eBRestarter.Core/Application/Api/Ports/Outbound/IOutboundPortApiAuthenticationProvider.cs#L5) | Outbound | Shared | `AdapterEVisitorApiAuthenticationProvider` | HTTP / web APIs |
| [`IOutboundPortAppPathProvider`](eBRestarter.Core/Application/Platform/Ports/Outbound/IOutboundPortAppPathProvider.cs#L3) | Outbound | Shared | `AdapterWindowsAppPathProvider` | – |
| [`IOutboundPortApplicationLogger`](eBRestarter.Core/Application/Common/Ports/Outbound/IOutboundPortApplicationLogger.cs#L6) | Outbound | Shared | `AdapterMicrosoftExtensionsLoggerWrapper` | – |
| [`IOutboundPortApplicationValidator`](eBRestarter.Core/Application/Common/Ports/Outbound/IOutboundPortApplicationValidator.cs#L5) | Outbound | Shared | `AdapterFluentValidationWrapper` | – |
| [`IOutboundPortEVisitorApiProvider`](eBRestarter.Core/Application/Api/Ports/Outbound/IOutboundPortEVisitorApiProvider.cs#L5) | Outbound | Shared | `AdapterEVisitorApiProvider` | HTTP / web APIs |
| [`IOutboundPortEncryption`](eBRestarter.Core/Application/Platform/Ports/Outbound/IOutboundPortEncryption.cs#L3) | Outbound | Shared | `AdapterWindowsEncryptionUtility` | Secret store |
| [`IOutboundPortOsAppPathProvider`](eBRestarter.Core/Application/Platform/Ports/Outbound/IOutboundPortOsAppPathProvider.cs#L3) | Outbound | Shared | `AdapterWindowsOsAppPathProvider` | – |
| [`IOutboundPortOsProcessControl`](eBRestarter.Core/Application/Platform/Ports/Outbound/IOutboundPortOsProcessControl.cs#L3) | Outbound | Shared | `AdapterWindowsProcessControlWrapper` | Processes, Operating system |
| [`IOutboundPortProcessInfoProvider`](eBRestarter.Core/Application/Platform/Ports/Outbound/IOutboundPortProcessInfoProvider.cs#L3) | Outbound | Shared | `AdapterProcessInfoProvider` | – |
| [`IOutboundPortSystemConfigurationRepository`](eBRestarter.Core/Application/Platform/Ports/Outbound/IOutboundPortSystemConfigurationRepository.cs#L3) | Outbound | Shared | `AdapterWindowsRegistryRepository` | Windows Registry |
| [`IOutboundPortHardwareInfoProvider`](eBRestarter.Core/Application/SystemInfo/Ports/Outbound/IOutboundPortHardwareInfoProvider.cs#L5) | Outbound | SystemInfo | `AdapterWmiHardwareProvider` | Operating system |
| [`IOutboundPortNetworkProvider`](eBRestarter.Core/Application/SystemInfo/Ports/Outbound/IOutboundPortNetworkProvider.cs#L5) | Outbound | SystemInfo | `AdapterWindowsNetworkProvider` | – |
| [`IOutboundPortOsEditionProvider`](eBRestarter.Core/Application/SystemInfo/Ports/Outbound/IOutboundPortOsEditionProvider.cs#L3) | Outbound | SystemInfo | `AdapterWmiHardwareProvider` | Operating system |
| [`IOutboundPortSystemInfoProvider`](eBRestarter.Core/Application/SystemInfo/Ports/Outbound/IOutboundPortSystemInfoProvider.cs#L3) | Outbound | SystemInfo | `AdapterWindowsSystemInfoProvider` | – |
| [`IOutboundPortAppVersionInfoProvider`](eBRestarter.Core/Application/Platform/Ports/Outbound/IOutboundPortAppVersionInfoProvider.cs#L3) | Outbound | Update | `AdapterWindowsAppVersionInfoProvider` | – |
| [`IOutboundPortUpdate`](eBRestarter.Core/Application/Update/Ports/Outbound/IOutboundPortUpdate.cs#L5) | Outbound | Update | `AdapterGitHubUpdateService` | HTTP / web APIs |

</details>

<details>
<summary><b>Projects & dependencies</b> (7)</summary>

```mermaid
flowchart LR
  classDef driving fill:#e3eefb,stroke:#2a78d6,color:#121211
  classDef core fill:#fde8de,stroke:#eb6834,color:#121211
  classDef domain fill:#dcf5ea,stroke:#1baf7a,color:#121211
  classDef shared fill:#dcefdc,stroke:#008300,color:#121211
  classDef driven fill:#fbe6ee,stroke:#e87ba4,color:#121211
  classDef other fill:#ecebe7,stroke:#8d8b84,color:#121211
  subgraph g_driving["Inbound adapters"]
    p2["eBRestarter.Desktop.WinUI3"]:::driving
    p3["eBRestarter.Presentation"]:::driving
  end
  subgraph g_core["Application"]
    p1["eBRestarter.Application"]:::core
  end
  subgraph g_domain["Domain"]
    p0["eBRestarter.Domain"]:::domain
  end
  subgraph g_driven["Outbound adapters"]
    p4["eBRestarter.Infrastructure"]:::driven
  end
  p1 --> p0
  p2 --> p4
  p2 --> p3
  p3 --> p1
  p4 --> p1
```

| Project | Layer | Framework | Types |
|---|---|---|---|
| [eBRestarter.Domain](eBRestarter.Core/Domain/eBRestarter.Domain.csproj) | Domain | net11.0 | 9 |
| [eBRestarter.Application](eBRestarter.Core/Application/eBRestarter.Application.csproj) | Application | net11.0 | 132 |
| [eBRestarter.Desktop.WinUI3](eBRestarter.Desktop.WinUI3/eBRestarter.Desktop.WinUI3.csproj) | Inbound adapters | net11.0-windows10.0.26100.0 | 61 |
| [eBRestarter.Presentation](eBRestarter.Presentation/eBRestarter.Presentation.csproj) | Inbound adapters | net11.0 | 46 |
| [eBRestarter.Infrastructure](eBRestarter.Infrastructure/eBRestarter.Infrastructure.csproj) | Outbound adapters | net11.0-windows10.0.26100.0 | 66 |
| [eBRestarter.XUnit.Test](eBRestarter.XUnit.Test/eBRestarter.XUnit.Test.csproj) | Tests | net11.0-windows10.0.26100.0 | 0 |
| [eBRestarter.Benchmarks](eBRestarter.Benchmarks/eBRestarter.Benchmarks.csproj) | Tooling | net11.0-windows10.0.26100.0 | 0 |

</details>

### Dependency rules

All 389 checked dependencies between layers point inwards.

<details>
<summary>Type references between layers (row uses column). Bold: violations. Asterisk: forbidden direction used only in the composition root or as an accepted dependency.</summary>

| | Inbound adapters | Application | Domain | Outbound adapters |
|---|---:|---:|---:|---:|
| **Inbound adapters** | 234 | 134 | 9 | · |
| **Application** | · | 200 | 7 | · |
| **Domain** | · | · | 5 | · |
| **Outbound adapters** | · | 228 | 11 | 105 |

</details>

<details>
<summary><b>Metrics</b></summary>

Instability by layer: Inbound adapters 0.61 · Outbound adapters 1.00 · Application 0.08 · Domain 0.00 – it decreases from the outside in, as the dependency rule expects.

Use cases with a test file: 12 of 20.

Since 2026-11-28: Adapters 52 → 53, open entry points 17 → 18.

| Project | Layer | Types | Ca | Ce | Instability | Abstractness |
|---|---|---:|---:|---:|---:|---:|
| eBRestarter.Domain | Domain | 9 | 16 | 0 | 0.00 | 0.22 |
| eBRestarter.Application | Application | 121 | 70 | 6 | 0.08 | 0.37 |
| eBRestarter.Desktop.WinUI3 | Inbound adapters | 61 | 0 | 39 | 1.00 | 0.07 |
| eBRestarter.Presentation | Inbound adapters | 43 | 37 | 19 | 0.34 | 0.28 |
| eBRestarter.Infrastructure | Outbound adapters | 64 | 0 | 47 | 1.00 | 0.09 |

After Robert C. Martin, counted by types: Ca are the types of other projects using a type of the project, Ce the types of the project using a type of another project. Instability is Ce / (Ca + Ce), from 0 (only used) to 1 (only uses); abstractness the share of interfaces and abstract classes. A domain of entities is stable and concrete – intended in a hexagonal architecture.

</details>

### Interactive view

Class diagram, use cases, folder structure and all dependencies are shown in the interactive architecture suite: [docs/architecture/index.html](docs/architecture/index.html)

On GitHub the link shows the source; to view the page, open the file locally in a browser.
<!-- architecture-atlas:end -->

## Tech Stack

- **Framework:** .NET 11.0
- **UI:** WinUI 3 (Windows App SDK), CommunityToolkit.Mvvm, LiveChartsCore
- **Hosting:** `Microsoft.Extensions.Hosting` (dependency injection, logging), Serilog file sink
- **Validation:** FluentValidation behind the `IOutboundPortApplicationValidator` port
- **HTTP:** `IHttpClientFactory` with the standard resilience pipeline; RestSharp for the eBesucher API and the GitHub update check
- **Testing:** xUnit v3, NSubstitute, Shouldly, `FakeTimeProvider`, WireMock.Net, ArchUnitNET
- **Build:** Central Package Management (`Directory.Packages.props`), shared settings in `Directory.Build.props`, lock files, GitHub Actions (`build.yml`, `security.yml`)

## Getting Started (Developers)

### Prerequisites
- Windows 11 (64-bit) / Windows 10 Version 1809+ (Build 17763+)
- .NET 11 SDK (11.0.100+)
- Visual Studio 2026 / Visual Studio 2022 (v17.13+) with Windows App SDK workload

### Hardware Baseline (.NET 11 & ReadyToRun)
In accordance with the .NET 11 execution baseline (`PERF-AOT-002`), all deployment targets, CI/CD build agents, and developer machines must satisfy the following architectural processor baselines:
- **x64 (Intel 64 / AMD64):** Minimum baseline **x86-64-v2** (mandatory support for `CMPXCHG16B`, `LAHF-SAHF`, `POPCNT`, `SSE3`, `SSSE3`, `SSE4.1`, `SSE4.2`). Legacy CPUs lacking these instruction sets cannot boot the application (*"The current CPU is missing one or more of the baseline instruction sets"*).
  - *ReadyToRun (R2R) Acceleration:* Precompiled Windows desktop binaries target **x86-64-v3** (`AVX`, `AVX2`, `BMI1`, `BMI2`, `FMA3`) for near-instant cold starts. On supported x86-64-v2 CPUs lacking AVX2, the runtime gracefully falls back to JIT compilation during startup.
- **ARM64 (Windows on ARM):** Mandatory support for **LSE** (Large System Extensions / `armv8.1-a+`). Precompiled R2R images target `armv8.2-a + RCPC`. Older ARM64 hardware without LSE is unsupported by .NET 11.

### Building the Project
1. Clone the repository.
2. Open `eBRestarter.sln` in Visual Studio.
3. Set `eBRestarter.Desktop.WinUI3` as the startup project.
4. Build and run (F5).

From the command line:
```bash
dotnet build eBRestarter.Desktop.WinUI3/eBRestarter.Desktop.WinUI3.csproj -p:Platform=x64
```

### Running Tests
```bash
dotnet test eBRestarter.XUnit.Test/eBRestarter.XUnit.Test.csproj
```

The tests are tagged by category (`Unit`, `Integration`, `Architecture`); filter with `--filter "Category=Unit"`.

- **Architecture tests** (`ArchitectureTests/`) check the classification rules described above and the dependency rules on the compiled assemblies: the domain depends on nothing, the application neither on infrastructure nor on OS APIs, ViewModels only use application services and never an outbound port (any application interface the infrastructure implements), and only the composition root of the WinUI project references the infrastructure. A composition test builds the real DI container with `ValidateOnBuild`.
- **ViewModel tests** run without WinUI thanks to the presentation project; `ImmediateUiDispatcher` replaces the UI thread.
- Time-based logic uses `FakeTimeProvider`, the restarter cycle is tested with substituted phase handlers.

### Updating the architecture documentation

The section *Architecture* above, its diagrams and the interactive view in `docs/architecture/` are generated from the source code by [ArchitectureAtlas](https://github.com/contentdome-dev/ArchitectureAtlas), configured in `architecture-atlas.json`. Do not edit them by hand; regenerate them after structural changes:

```bash
architecture-atlas generate   # rewrites the generated section and docs/architecture/
architecture-atlas check      # fails if the documentation is out of date or a dependency rule is broken
```

ArchitectureAtlas is not on nuget.org yet; its README describes how to install it from source.

## Features

- **Automated Browser Orchestration:** Starts, monitors and closes the surf browser (Chrome, Edge, Brave, Vivaldi, Firefox) in its own profile.
- **System Cleanup:** Clears cache and cookies of the eBRestarter browser profile on a configurable schedule.
- **Process Monitoring:** Detects when the surf browser was closed and restarts it after a cooldown.
- **OS Integration:** Manages Windows Auto-Logon, autostart and scheduled computer restarts.
- **API Integration & Analytics:** Connects to the eBesucher REST API to fetch and visualize earning statistics, network traffic and IP information.

---
*Disclaimer: eBRestarter is an unofficial tool and is not affiliated with TurboAd GmbH.*
