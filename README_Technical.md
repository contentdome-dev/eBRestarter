# eBRestarter

**An unofficial tool that regularly restarts and cleans up the browser for the eBesucher Surfbar, built with Hexagonal (Ports and Adapters) Architecture, DDD principles, and WinUI 3.**

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="assets/uebersicht-dunkel.png">
  <img src="assets/uebersicht-hell.png" alt="eBRestarter main window with sample data">
</picture>

For features, requirements, privacy and uninstalling, see the [README](README.md) (in German).

## Overview

eBRestarter is a desktop application that aims to keep the eBesucher Surfbar stable. It restarts the browser at set intervals and can clear its cache and cookies on a schedule.

This project was built to demonstrate professional-level competency in modern C# development, showcasing **Clean Architecture**, **Domain-Driven Design (DDD)**, and **SOLID principles** within a Windows desktop environment.

## Architecture principles

The solution follows **Ports and Adapters (Hexagonal Architecture)**. The dependency direction is enforced by project references and by architecture tests, not by naming conventions.

```mermaid
graph LR
    subgraph Desktop [eBRestarter.Desktop.WinUI3 - composition root and views]
        Views[XAML views, converters]
        UiServices[WinUI parts of the UI services: dialogs, navigation, dispatcher, resources]
    end

    subgraph Presentation [eBRestarter.Presentation - no WinUI dependency]
        ViewModels[ViewModels]
        UiContracts[UI service contracts]
        UiLogic[Framework-free UI logic: dialog queue, localization cache, display helpers]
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
    UiServices --> UiLogic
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
| `eBRestarter.Core/Application` | Use cases and application services (restarter cycle, cleanup, computer restart, API account, browser catalog, settings store). The ViewModels reach the services through inbound ports (`IInboundPort*`) and inject the use cases directly; everything the application needs from outside goes through outbound ports (`IOutboundPort*`). It never accesses processes, files or the registry directly. |
| `eBRestarter.Infrastructure` | Adapters for the outbound ports: browsers, processes, registry, file system, settings file, eBesucher API, GitHub update, FluentValidation. Also the DI registrations of core and infrastructure. |
| `eBRestarter.Presentation` | ViewModels, the contracts of the UI services (`IDialogService`, `IUiDispatcher`, `ILocalizationProvider` ...) and every part of the UI that does not need WinUI: the dialog queue, the localization cache, the URL launcher, the navigation routes and helpers for formatting and display. Targets plain `net11.0` without WinUI, so all of it is unit- and mutation-tested. |
| `eBRestarter.Desktop.WinUI3` | XAML views and the WinUI parts of the UI services, which call into the presentation and keep only the WinUI and Windows calls (for example the resource map and the shell launch in `BehavioralComponents/Wrappers`). `App.xaml.cs` and `BehavioralComponents/Extensions/DependencyInjection/` form the composition root, the only place that references the infrastructure. |

### Folder structure: feature slices with classification

The structure combines two axes:

- **Feature slices on top** (`Api`, `AutoLogon`, `Browsers`, `Cleanup`, `ComputerRestart`, `RestartCycle`, `Settings`, `SystemInfo`, `Update`, plus `Platform` for OS abstractions shared by several features and `Common` for cross-cutting concerns). In the application and the infrastructure, everything that belongs to a feature lives in one folder per layer, for example `Core/Application/Browsers` and `Infrastructure/Browsers`.
- **Classification below**, using the same vocabulary everywhere. Layers without slices only use the classification:

| Layer | Classification folders |
|---|---|
| Domain (no slices) | `ValueObjects`, `Services`, `Policies`, `Validators` |
| Application | `UseCases`, `Ports/Inbound`, `Ports/Outbound`, `BehavioralComponents/{Services,Handlers,Providers,Extensions}`, `ObjectArchetypes/{DTOs,Enums,Models,Constants}`, `Attributes` |
| Infrastructure | `Adapters/Outbound`, `BehavioralComponents/{Clients,Services,Serialization,Validators,Wrappers,...}`, `ObjectArchetypes/{DTOs,Enums,Models,Constants}` |
| Presentation (no slices) | `UIStateComponents/ViewModels/{Pages,Dialogs,Components}`, `BehavioralComponents/{Services,Handlers,Providers,Helpers}` (each with `Interfaces`), `ObjectArchetypes/{DTOs,Enums,Models,Constants}` |
| Desktop.WinUI3 (no slices) | `VisualUIComponents/{Pages,Dialogs,Controls,Windows,Converters}`, `BehavioralComponents/{Services,Handlers,Providers,Helpers,Wrappers,Behaviors,Extensions}` |

Example: `Core/Application/Browsers/Ports/Outbound/IOutboundPortBrowser.cs` is implemented by `Infrastructure/Browsers/Adapters/Outbound/AdapterChromeBrowserWrapper.cs`; `Core/Application/Cleanup/UseCases/DeleteBrowserContentUseCase.cs` returns `Cleanup/ObjectArchetypes/DTOs/DeleteBrowserContentResult`.

### Naming and classification rules

| Kind | Name | Location | Meaning |
|---|---|---|---|
| Inbound port | `IInboundPort*` | `<Feature>.Ports.Inbound` | Entry point of the core, implemented by the application itself and used by the ViewModels or `App`. |
| Outbound port | `IOutboundPort*` | `<Feature>.Ports.Outbound` | Something the core needs from outside, implemented by an adapter. |
| Adapter | `Adapter*` | `<Feature>.Adapters.Outbound` (Infrastructure) | Implements one or more outbound ports. |
| Use case | `*UseCase` | `<Feature>.UseCases` | One user-facing operation. |
| ViewModel | `ViewModel*` | `UIStateComponents.ViewModels` | Derives from `ObservableObject`. |
| Behavioral component | `*Service`, `*Handler`, `*Provider`, `*Helper`, `*Wrapper` | `*.BehavioralComponents.Services`, `.Handlers`, `.Providers`, `.Helpers`, `.Wrappers` | A class is named after the kind of its folder. Interfaces are named after the capability they offer (e.g. `IUiDispatcher`, `IProcess`). |
| Object archetype | any | `*.ObjectArchetypes.*` | Data only (DTOs, enums, models, constants); never depends on use cases, ports, services or adapters. |

These rules are not only conventions: `ArchitectureTests/ClassificationRuleTests.cs` checks them on the compiled assemblies. An application interface that the infrastructure implements must be named `IOutboundPort*`, an `IInboundPort*` must be implemented by the application, every class implementing an outbound port must be an `Adapter*` in `Adapters/Outbound`, use cases must live in `UseCases`, classes in `BehavioralComponents/Services`, `Handlers`, `Providers`, `Helpers` and `Wrappers` must end with `Service`, `Handler`, `Provider`, `Helper` or `Wrapper`, object archetypes must not depend on behavior, and the domain value objects must be immutable. The WinUI assembly of the desktop project cannot be loaded into the test process, so the naming rule for its behavioral components and the composition-root rule are checked on its sources (`ArchitectureTests/DesktopSources.cs`).

### Key decisions

1. **Dedicated browser profile.** eBRestarter starts every browser with its own profile (`--user-data-dir` for Chromium, `-profile` for Firefox) below `%LocalAppData%\Skylar\eBRestarter\BrowserProfiles`. Closing, the running check and the cache/cookie cleanup only affect processes and folders of that profile (processes are identified by their command line). The user's own browser windows and personal profiles are never touched. The browser is first asked to close its window; it is terminated only if it is still running after a grace period, and the app then waits up to 5 seconds for it to end. If WMI cannot list the command lines, the state counts as unknown: the browser counts as running and nothing is closed.
2. **One owner for the settings.** `IInboundPortSettingsStore` holds the current immutable `AppConfig`. Every change goes through `Update(config => config with { ... })`, which applies the change to the latest snapshot while holding a lock, so concurrent changes (UI and background cycle) cannot overwrite each other. `Changed` notifies the UI, so ViewModels do not exchange messages to keep each other in sync; handlers read `Current` on the UI thread, because two events can arrive in the opposite order. If the file cannot be written (a virus scanner or a backup locks it), the change still applies, `Changed` and then `SaveFailed` are raised and `Update` throws `SettingsNotSavedException`. A schedule that was just advanced therefore never repeats a cleanup or a restart. The UI tells the user through `SaveFailed`, because a change made through data binding (theme, sliders, switches) never passes its exception on to the UI thread; background services also log the exception they catch.
3. **Crash-safe settings file.** The JSON file is written to a temporary file, flushed and swapped in with `File.Replace`, keeping the previous version as `.bak`. A corrupted file falls back to the backup, then to the defaults, and is kept as `.corrupt-<timestamp>` for analysis; a locked file is read up to three times. Values that the options do not offer (for example from an edited file) are moved into the offered ranges when the file is loaded (`Normalize` of the domain records). The API key is encrypted with DPAPI by a repository decorator; a key that cannot be decrypted is written back unchanged until the credentials are replaced or removed.
4. **No UI text in the core.** Use cases report states and reasons (`RestarterCycleProgress` with `CycleNotice`, `CleanupStage`, `CleanupFailureReason`, `ApiCredentialsCheck`); the ViewModels turn them into localized text. Details of failures go to the log.
5. **Typed results.** Use cases return C# 15 unions or small result records instead of throwing for expected outcomes (for example `DeleteBrowserContentResult`, `ConfigureAutoLogonResult`).
6. **Explicit composition.** Validators and JSON contexts are registered or generated explicitly instead of being discovered through reflection. Trimming stays off for the published app because WMI, COM interop, RestSharp and Serilog are not trim-compatible.
7. **The agent keeps running.** `Program.cs` replaces the generated entry point (`DISABLE_XAML_GENERATED_MAIN`): a second start hands its activation to the running instance (`AppInstance.FindOrRegisterForKey`), which shows its window, so two cycles never work on the same profile. An exception that reaches the UI thread ends the app only if it is a programming error; failures of the surroundings (I/O, access, network, an unsaved setting) only show a message (`UnhandledUiExceptionHandler`). The restart scheduler checks again at the next tick after a failed check, and the app only exits for a restart that Windows accepted.
8. **No user name in the log files.** A Serilog formatter replaces the user profile folder with `%USERPROFILE%` in every line, including exceptions and JSON properties.

<!-- architecture-atlas:start -->
## Architecture

> Generated by ArchitectureAtlas from the source code – do not edit by hand.

**Hexagonal architecture** · 5 projects excluding tests · 19 use cases · 33 outbound ports · 55 adapters · Rules satisfied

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
| Windows WinTrust | Checks the Authenticode signature of a downloaded browser installer before it starts; the revocation check may contact the certificate authorities | WinVerifyTrust, Authenticode | – | `AdapterWindowsAuthenticodeVerifier` |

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
<summary><b>Use Cases</b> (19)</summary>

| Feature | Use Case | Outbound ports | Called from |
|---|---|---|---|
| AutoLogon | [`ConfigureAutoLogonUseCase`](eBRestarter.Core/Application/AutoLogon/UseCases/ConfigureAutoLogonUseCase.cs#L11) | `IOutboundPortApplicationLogger`, `IOutboundPortApplicationValidator`, `IOutboundPortCredentialValidationProvider`, `IOutboundPortOsAutoLogonRepository` +1 more | `ViewModelOptionsGeneral` |
| Browsers | [`BrowserCatalogService`](eBRestarter.Core/Application/Browsers/BehavioralComponents/Services/BrowserCatalogService.cs#L10) | `IOutboundPortBrowserDiscoveryProvider`, `IOutboundPortBrowserFactory` | `ViewModelBrowserAddonStatus`, `ViewModelBrowserItem`, `ViewModelDeleteBrowserContent`, `ViewModelInstallAddOn` +3 more |
| Browsers | [`DownloadBrowserUseCase`](eBRestarter.Core/Application/Browsers/UseCases/DownloadBrowserUseCase.cs#L12) | `IOutboundPortApplicationLogger`, `IOutboundPortExecutableSignatureVerifier`, `IOutboundPortFileSystem`, `IOutboundPortHttpDownload` +2 more | `ViewModelBrowserItem`, `ViewModelInstalledBrowsers` |
| Browsers | [`TabRestarterExtensionService`](eBRestarter.Core/Application/Browsers/BehavioralComponents/Services/TabRestarterExtensionService.cs#L11) | `IOutboundPortBrowserExtensionDeployment`, `IOutboundPortBrowserExtensionPathProvider`, `IOutboundPortFileSystem`, `IOutboundPortOsProcessControl` +1 more | `ViewModelOptionsExtension` |
| Browsers | [`ToggleEdgeStartupBoostUseCase`](eBRestarter.Core/Application/Browsers/UseCases/ToggleEdgeStartupBoostUseCase.cs#L11) | `IOutboundPortApplicationLogger`, `IOutboundPortBrowserConfigRepository`, `IOutboundPortBrowserFactory`, `IOutboundPortSystemInfoProvider` | `ViewModelTurnOffEdgeStartupBoost` |
| Cleanup | [`DeleteBrowserContentUseCase`](eBRestarter.Core/Application/Cleanup/UseCases/DeleteBrowserContentUseCase.cs#L15) | `IOutboundPortApplicationLogger`, `IOutboundPortApplicationValidator`, `IOutboundPortBrowserFactory`, `IOutboundPortFileDeletion` | `ViewModelDeleteBrowserContent` |
| Cleanup | [`ScheduleBrowserCleanupUseCase`](eBRestarter.Core/Application/Cleanup/UseCases/ScheduleBrowserCleanupUseCase.cs#L10) | – | `ViewModelRestarterProperties` |
| ComputerRestart | [`ComputerRestartService`](eBRestarter.Core/Application/ComputerRestart/BehavioralComponents/Services/ComputerRestartService.cs#L14) | `IOutboundPortApplicationLifetime`, `IOutboundPortApplicationLogger`, `IOutboundPortOsProcessControl` | `App` |
| ComputerRestart | [`ScheduleComputerRestartUseCase`](eBRestarter.Core/Application/ComputerRestart/UseCases/ScheduleComputerRestartUseCase.cs#L9) | – | `ViewModelOptionsGeneral` |
| RestartCycle | [`RestartTaskDisplayStateHandler`](eBRestarter.Core/Application/RestartCycle/BehavioralComponents/Handlers/RestartTaskDisplayStateHandler.cs#L8) | – | `ViewModelRestartTask` |
| RestartCycle | [`RestarterCycleService`](eBRestarter.Core/Application/RestartCycle/BehavioralComponents/Services/RestarterCycleService.cs#L20) | `IOutboundPortApplicationLogger`, `IOutboundPortApplicationValidator`, `IOutboundPortBrowser`, `IOutboundPortBrowserFactory` | `ViewModelRestartTask` |
| Settings | [`OpenSettingsFolderUseCase`](eBRestarter.Core/Application/Settings/UseCases/OpenSettingsFolderUseCase.cs#L5) | `IOutboundPortOsAppPathProvider`, `IOutboundPortOsProcessControl` | `ViewModelOptionsGeneral` |
| Settings | [`SettingsStoreService`](eBRestarter.Core/Application/Settings/BehavioralComponents/Services/SettingsStoreService.cs#L8) | `IOutboundPortEVisitorConfigRepository` | `UnhandledUiExceptionHandler`, `ViewModelDeleteBrowserContent`, `ViewModelGeneralOverview`, `ViewModelInstalledBrowsers` +4 more |
| Settings | [`StartupConfigProvider`](eBRestarter.Core/Application/Settings/BehavioralComponents/Providers/StartupConfigProvider.cs#L6) | – | `App` |
| Settings | [`ToggleAppAutoStartUseCase`](eBRestarter.Core/Application/Settings/UseCases/ToggleAppAutoStartUseCase.cs#L6) | `IOutboundPortAutoStartRepository` | `ViewModelOptionsGeneral` |
| Shared | [`EVisitorAccountService`](eBRestarter.Core/Application/Api/BehavioralComponents/Services/EVisitorAccountService.cs#L11) | `IOutboundPortApiAuthenticationProvider`, `IOutboundPortEVisitorApiProvider`, `IOutboundPortFileSystem` | `ViewModelActivateApi`, `ViewModelGeneralOverview`, `ViewModelOptionsApi` |
| SystemInfo | [`NetworkInfoProvider`](eBRestarter.Core/Application/SystemInfo/BehavioralComponents/Providers/NetworkInfoProvider.cs#L10) | `IOutboundPortNetworkProvider` | `ViewModelNetworkTraffic` |
| SystemInfo | [`SystemInformationProvider`](eBRestarter.Core/Application/SystemInfo/BehavioralComponents/Providers/SystemInformationProvider.cs#L9) | `IOutboundPortHardwareInfoProvider`, `IOutboundPortOsEditionProvider`, `IOutboundPortSystemInfoProvider` | `ViewModelInfocenter` |
| Update | [`ManageApplicationUpdatesUseCase`](eBRestarter.Core/Application/Update/UseCases/ManageApplicationUpdatesUseCase.cs#L10) | `IOutboundPortAppVersionInfoProvider`, `IOutboundPortUpdate` | `EBRestarter`, `ViewModelAbout`, `ViewModelUpdateCheck` |

</details>

<details>
<summary><b>Personal data</b> (10)</summary>

10 types with personal data, processed by 6 use cases.

| Type | Fields | Use Cases | Stored in | Possible recipients |
|---|---|---|---|---|
| [`ApiCredentials`](eBRestarter.Core/Application/Api/ObjectArchetypes/DTOs/ApiCredentials.cs#L3) | Name: `Username` | `EVisitorAccountService` | – | eBesucher |
| [`ApiRequest`](eBRestarter.Infrastructure/Api/ObjectArchetypes/Models/ApiRequest.cs#L5) – only requests for points and the login check contain the eBesucher user name and API key; update checks on GitHub and IP requests do not | Name: `Username`; Credentials: `Password` | `EVisitorAccountService`, `ManageApplicationUpdatesUseCase` | – | eBesucher, GitHub Releases |
| [`AppConfig`](eBRestarter.Core/Domain/ValueObjects/AppConfig.cs#L10) – eBesucher user name of the surf account, stored in the settings file | Name: `Username` | `RestarterCycleService`, `SettingsStoreService` | – | – |
| [`AutoLogonCredentials`](eBRestarter.Core/Application/AutoLogon/ObjectArchetypes/DTOs/AutoLogonCredentials.cs#L3) – Windows account from the auto-logon dialog | Name: `Username`; Credentials: `Password` | – | – | – |
| [`AutoLogonDialogLayout`](eBRestarter.Presentation/ObjectArchetypes/DTOs/Presentation/AutoLogonDialogLayout.cs#L12) – current Windows user name and domain that prefill the auto-logon dialog; not stored | Name: `Username` | – | – | – |
| [`ConfigureAutoLogonRequest`](eBRestarter.Core/Application/AutoLogon/ObjectArchetypes/DTOs/ConfigureAutoLogonRequest.cs#L3) – Windows account for the automatic logon, stored in the registry; Windows stores the password as an LSA secret | Name: `Username`; Credentials: `Password` | `ConfigureAutoLogonUseCase` | – | – |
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
| [`IInboundPortSettingsStore`](eBRestarter.Core/Application/Settings/Ports/Inbound/IInboundPortSettingsStore.cs#L14) | Inbound | Settings | `SettingsStoreService` | – |
| [`IInboundPortStartupConfigProvider`](eBRestarter.Core/Application/Settings/Ports/Inbound/IInboundPortStartupConfigProvider.cs#L5) | Inbound | Settings | `StartupConfigProvider` | – |
| [`IInboundPortEVisitorAccountService`](eBRestarter.Core/Application/Api/Ports/Inbound/IInboundPortEVisitorAccountService.cs#L9) | Inbound | Shared | `EVisitorAccountService` | – |
| [`IInboundPortNetworkInfoProvider`](eBRestarter.Core/Application/SystemInfo/Ports/Inbound/IInboundPortNetworkInfoProvider.cs#L5) | Inbound | SystemInfo | `NetworkInfoProvider` | – |
| [`IInboundPortSystemInformationProvider`](eBRestarter.Core/Application/SystemInfo/Ports/Inbound/IInboundPortSystemInformationProvider.cs#L6) | Inbound | SystemInfo | `SystemInformationProvider` | – |
| [`IOutboundPortActiveDirectoryProvider`](eBRestarter.Core/Application/AutoLogon/Ports/Outbound/IOutboundPortActiveDirectoryProvider.cs#L5) | Outbound | AutoLogon | `AdapterWindowsActiveDirectoryProvider` | – |
| [`IOutboundPortCredentialValidationProvider`](eBRestarter.Core/Application/AutoLogon/Ports/Outbound/IOutboundPortCredentialValidationProvider.cs#L3) | Outbound | AutoLogon | `AdapterWindowsCredentialValidationProvider` | – |
| [`IOutboundPortOsAutoLogonRepository`](eBRestarter.Core/Application/AutoLogon/Ports/Outbound/IOutboundPortOsAutoLogonRepository.cs#L3) | Outbound | AutoLogon | `AdapterWindowsAutoLogonRepository` | – |
| [`IOutboundPortBrowserConfigRepository`](eBRestarter.Core/Application/Browsers/Ports/Outbound/IOutboundPortBrowserConfigRepository.cs#L3) | Outbound | Browsers | `AdapterWindowsStartupRepository` | – |
| [`IOutboundPortBrowserDiscoveryProvider`](eBRestarter.Core/Application/Browsers/Ports/Outbound/IOutboundPortBrowserDiscoveryProvider.cs#L5) | Outbound | Browsers | `AdapterWindowsBrowserDiscoveryProvider` | – |
| [`IOutboundPortBrowserExtensionDeployment`](eBRestarter.Core/Application/Browsers/Ports/Outbound/IOutboundPortBrowserExtensionDeployment.cs#L3) | Outbound | Browsers | `AdapterWindowsBrowserExtensionDeploymentProvider` | File system |
| [`IOutboundPortBrowserExtensionPathProvider`](eBRestarter.Core/Application/Browsers/Ports/Outbound/IOutboundPortBrowserExtensionPathProvider.cs#L3) | Outbound | Browsers | `AdapterWindowsBrowserExtensionDeploymentProvider` | File system |
| [`IOutboundPortBrowserFactory`](eBRestarter.Core/Application/Browsers/Ports/Outbound/IOutboundPortBrowserFactory.cs#L5) | Outbound | Browsers | `AdapterBrowserFactory` | – |
| [`IOutboundPortExecutableSignatureVerifier`](eBRestarter.Core/Application/Platform/Ports/Outbound/IOutboundPortExecutableSignatureVerifier.cs#L3) | Outbound | Browsers | `AdapterWindowsAuthenticodeVerifier` | – |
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
| [`IOutboundPortUpdate`](eBRestarter.Core/Application/Update/Ports/Outbound/IOutboundPortUpdate.cs#L6) | Outbound | Update | `AdapterGitHubUpdateService` | HTTP / web APIs |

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
| [eBRestarter.Domain](eBRestarter.Core/Domain/eBRestarter.Domain.csproj) | Domain | net11.0 | 8 |
| [eBRestarter.Application](eBRestarter.Core/Application/eBRestarter.Application.csproj) | Application | net11.0 | 137 |
| [eBRestarter.Desktop.WinUI3](eBRestarter.Desktop.WinUI3/eBRestarter.Desktop.WinUI3.csproj) | Inbound adapters | net11.0-windows10.0.26100.0 | 63 |
| [eBRestarter.Presentation](eBRestarter.Presentation/eBRestarter.Presentation.csproj) | Inbound adapters | net11.0 | 67 |
| [eBRestarter.Infrastructure](eBRestarter.Infrastructure/eBRestarter.Infrastructure.csproj) | Outbound adapters | net11.0-windows10.0.26100.0 | 79 |
| [eBRestarter.XUnit.Test](eBRestarter.XUnit.Test/eBRestarter.XUnit.Test.csproj) | Tests | net11.0-windows10.0.26100.0 | 0 |
| [eBRestarter.Benchmarks](eBRestarter.Benchmarks/eBRestarter.Benchmarks.csproj) | Tooling | net11.0-windows10.0.26100.0 | 0 |

</details>

### Dependency rules

All 412 checked dependencies between layers point inwards.

<details>
<summary>Type references between layers (row uses column). Bold: violations. Asterisk: forbidden direction used only in the composition root or as an accepted dependency.</summary>

| | Inbound adapters | Application | Domain | Outbound adapters |
|---|---:|---:|---:|---:|
| **Inbound adapters** | 277 | 148 | 10 | 2* |
| **Application** | · | 210 | 8 | · |
| **Domain** | · | · | 6 | · |
| **Outbound adapters** | · | 235 | 9 | 135 |

</details>

<details>
<summary><b>Metrics</b></summary>

Instability by layer: Inbound adapters 0.61 · Outbound adapters 0.98 · Application 0.09 · Domain 0.00 – it decreases from the outside in, as the dependency rule expects.

Use cases with a test file: 18 of 19.

Since 2026-11-28: Use Cases 20 → 19, Adapters 52 → 55, use cases without a test file 8 → 1, open entry points 17 → 20, types with personal data 9 → 10.

| Project | Layer | Types | Ca | Ce | Instability | Abstractness |
|---|---|---:|---:|---:|---:|---:|
| eBRestarter.Domain | Domain | 8 | 17 | 0 | 0.00 | 0.13 |
| eBRestarter.Application | Application | 125 | 74 | 7 | 0.09 | 0.36 |
| eBRestarter.Desktop.WinUI3 | Inbound adapters | 63 | 0 | 44 | 1.00 | 0.06 |
| eBRestarter.Presentation | Inbound adapters | 63 | 42 | 23 | 0.35 | 0.25 |
| eBRestarter.Infrastructure | Outbound adapters | 77 | 1 | 47 | 0.98 | 0.16 |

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
- **Testing:** xUnit v3, NSubstitute, Shouldly, `FakeTimeProvider`, WireMock.Net, ArchUnitNET, Stryker.NET (mutation testing); for the browser extension the Node.js test runner and StrykerJS
- **Build:** Central Package Management (`Directory.Packages.props`), shared settings in `Directory.Build.props`, lock files, GitHub Actions (`build.yml`, `security.yml`)

## Getting Started (Developers)

### Prerequisites
- Windows 11 (64-bit), the only supported and tested system. The technical minimum is Windows 10 version 1809 (build 17763, `TargetPlatformMinVersion`).
- .NET 11 SDK (11.0.100+)
- Visual Studio 2026 version 18.12 or later with the **WinUI application development** workload. Microsoft does not officially support .NET 11 in earlier versions.

### Hardware requirements
.NET 11 needs an x64 CPU that supports **x86-64-v2**, which includes SSE4.2 and POPCNT. Otherwise, the app does not start. Precompiled .NET code (ReadyToRun) can require **x86-64-v3**, which includes AVX2. On CPUs without it, this code is compiled when the app runs, so the app may start more slowly. Releases are built for x64 only. For details, see Microsoft's [hardware requirements for .NET 11](https://learn.microsoft.com/en-us/dotnet/core/compatibility/jit/11/minimum-hardware-requirements).

### Building the Project
1. Clone the repository.
2. Open `eBRestarter.sln` in Visual Studio.
3. Set `eBRestarter.Desktop.WinUI3` as the startup project.
4. Select the launch profile **eBRestarter.Desktop.WinUI3 (Unpackaged)**. The app is not packaged, so do not use the **(Package)** profile.
5. Build and run (F5).

From the command line:
```bash
dotnet build eBRestarter.Desktop.WinUI3/eBRestarter.Desktop.WinUI3.csproj -p:Platform=x64
```

A Debug build copies the Tab Restarter extension from `eBRestarter.TabRestarterExtension/TabRestarterExtension` to `%AppData%\TabRestarterExtension` the first time you open the extension options after the app starts, just as a release copies it from the app folder. Load the extension in the browser from `%AppData%\TabRestarterExtension`. After you change the extension, restart the app, open the extension options and reload the extension in the browser. The app writes the user's settings only into that copy, never into the repository.

### Running Tests
```bash
dotnet test eBRestarter.XUnit.Test/eBRestarter.XUnit.Test.csproj
```

The tests are tagged by category (`Unit`, `Integration`, `Architecture`, `Mutation`); filter with `--filter "Category=Unit"`.

- **Architecture tests** (`ArchitectureTests/`) check the classification rules described above and the dependency rules on the compiled assemblies: the domain depends on no other layer, the application depends neither on the infrastructure nor on the UI and does not use `Process`, `File`, `Directory` or `Registry`, ViewModels only use application services and never an outbound port (any application interface the infrastructure implements), and only the composition root of the WinUI project references the infrastructure or an outbound port. Composition tests build the DI container of the application and the infrastructure with `ValidateOnBuild` and check the dependencies of every ViewModel.
- **License tests** (`ArchitectureTests/LicenseNoticeTests.cs`) check that every shipped package in the lock file and every browser logo is listed, that the license texts exist and that the copyright in the app matches `NOTICE`. They do not check the .NET version, see [After a package or .NET update](#after-a-package-or-net-update).
- **ViewModel tests** and the tests of the other UI logic run without WinUI thanks to the presentation project; `ImmediateUiDispatcher` replaces the UI thread.
- Tests of time-based logic use `FakeTimeProvider`, and the restarter cycle is tested with substituted phase handlers.
- **Mutation tests** (`MutationTests/`) close the gaps that mutation testing found (see below). They are ordinary tests and run together with all others.

#### Mutation testing

[Stryker.NET](https://stryker-mutator.io/docs/stryker-net/introduction/) changes the compiled code of one project at a time in small steps (mutants), for example `>` to `>=` or `true` to `false`, and runs the tests against every mutant. A mutant that no test notices points to a gap in the tests. Stryker is a local tool of the test project (`eBRestarter.XUnit.Test/dotnet-tools.json`):

```powershell
.\eBRestarter.XUnit.Test\MutationTests\Run-MutationTests.ps1                       # Domain, Application, Presentation, Infrastructure
.\eBRestarter.XUnit.Test\MutationTests\Run-MutationTests.ps1 -Project Application  # one project
.\eBRestarter.XUnit.Test\MutationTests\Run-MutationTests.ps1 -Since main           # only the files changed compared to main
```

- The HTML reports are written to `eBRestarter.XUnit.Test/TestResults/Mutation/<project>/reports/`. A run of all four projects takes several minutes; `-Project` and `-Since` make it shorter.
- The settings are in `MutationTests/stryker-config.json`. Stryker uses the Microsoft Testing Platform runner (`mtp`), because the default VSTest runner cannot capture the coverage of xUnit v3 tests; Stryker still marks this runner as preview. Calls to logging methods, checks of the log level (`IsEnabled`) and `ConfigureAwait` are not mutated, and the architecture tests are skipped because they cannot notice a changed behavior.
- Stryker only mutates projects that the test project references directly. That is why the test project also references the domain and the application.
- The WinUI project is not mutated, because the tests cannot load WinUI. Its logic lives in the presentation and is mutated there, so only XAML, wiring and WinUI calls remain in it.
- Four thin wrappers are excluded in `mutate`, because they only contain a Windows call that a test must not make or whose mutants crash the test host: the credential check (`PrincipalContextWrapper`), exiting the app (`EnvironmentExitWrapper`), the signature check (`WinTrustWrapper`) and the LSA secret of the automatic logon (`LsaSecretWrapper`). The decisions around these calls stay in the adapters and are tested.
- Mutated code only runs inside the tests. These replace the ports for restarting, closing programs and logging on with substitutes, write only to temporary folders and to registry keys with random names, post `WM_CLOSE` only to a hidden window owned by the test (`MessageOnlyWindow`), and start and end only their own `cmd.exe` and `ping.exe` processes.
- Stryker replaces assemblies in the output folder of the test project. At the end, the script puts the original assemblies back and builds the test project again.

#### Tests of the Tab Restarter extension

The browser extension has its own tests in `eBRestarter.TabRestarterExtension/tests/`. They run the unchanged scripts with Node.js (22.18, or 24.11 and later) in an isolated context with fakes for the browser API (`chrome.*`), `fetch`, timers and the DOM, and with the `URL` class of Node.js. They also check the manifest: every file it names exists with exactly this spelling, no web page may read the extension's files, there is no script that the browser does not load, and Chrome (`service_worker`) and Firefox (`scripts`, from Firefox 121) start the same background script. Mutation testing uses [StrykerJS](https://stryker-mutator.io/docs/stryker-js/introduction/):

```powershell
cd eBRestarter.TabRestarterExtension
npm test                # unit tests; they need no packages
npm install             # once, for the mutation tests (development only)
npm run test:mutation   # report in TestResults/mutation/
```

None of these files is part of the extension that the browser loads.

### Updating the architecture documentation

The section *Architecture* above, its diagrams and the interactive view in `docs/architecture/` are generated from the source code by ArchitectureAtlas, configured in `architecture-atlas.json`. This tool is not publicly available yet. You do not need it to build the app. Do not edit the generated parts by hand. If you have the tool, regenerate them after changes:

```bash
architecture-atlas generate   # rewrites the generated section and docs/architecture/
architecture-atlas check      # fails if the documentation is out of date or a dependency rule is broken
```

## Features

- **Automated Browser Orchestration:** Starts, monitors and closes the surf browser (Chrome, Edge, Brave, Vivaldi, Firefox) in its own profile.
- **Browser Cleanup:** Clears the cache, cookies and stored website data in the eBRestarter profile of the selected browser, on request or on an optional schedule.
- **Process Monitoring:** Detects when the surf browser was closed and restarts it after a cooldown.
- **OS Integration:** Manages Windows Auto-Logon, autostart and scheduled computer restarts.
- **API Integration & Analytics:** Gets earning statistics and IP information from the eBesucher REST API and displays them. Days, months and years follow Europe/Berlin like eBesucher, whatever time zone the PC uses; a failed request shows the last values with a note instead of zero points. Network traffic comes from the local network interfaces.

## License

eBRestarter is licensed under the [Apache License 2.0](LICENSE). The copyright notice is in [NOTICE](NOTICE) and in `Directory.Build.props`. The about dialog shows it, as required by the Windows SDK license.

Packages and browser logos keep their own licenses. They are listed in [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt), and the full texts are in [licenses](licenses). The Windows App SDK and Windows SDK files, `coreclr.dll` and `Microsoft.DiaSymReader.Native.amd64.dll` from the .NET runtime, and the Visual C++ Redistributable in the installer are not open source and are covered by Microsoft's license terms. The Apache License does not cover `EVisitorAddOnInfo.png`, which shows the eBesucher add-on.

### After a package or .NET update

```powershell
powershell -ExecutionPolicy Bypass -File scripts\Update-ThirdPartyNotices.ps1
```

The script copies the license texts from the NuGet cache and rewrites `THIRD-PARTY-NOTICES.txt`. Review the changes before you commit them.

- After a .NET update, publish the app self-contained, run the script and publish again. Also check Microsoft's [license information for .NET on Windows](https://github.com/dotnet/core/blob/main/license-information-windows.md): it lists the .NET files that are not under the MIT license.
- It stops at a package it does not know, and at a package whose license differs from the list. Check the license of that package first, then update the list in the script.
- It warns about packages with a preview license that does not allow distribution. Update them before you publish a release.
- Some packages contain no license text. Their texts in `licenses` come from the source named in the list and have to be updated by hand. In the script, these components are marked with `KeepTexts`.

### Releases

The installer is built with Inno Setup. Its script is not part of this repository. Every release has to meet these requirements:

- **Version:** Increase `AssemblyVersion` and `FileVersion` in the desktop project. Name the release tag after the same version, for example `v2.1.0`. The update function ignores tags like `v2.1.0-beta`.
- **Self-contained app:** Publish the app self-contained for `win-x64`, so users do not have to install .NET. Publish a normal folder, not a single file. A single-file app would unpack itself at the first start and take up about twice as much space. If you do not use a publish profile, run:
  ```bash
  dotnet publish eBRestarter.Desktop.WinUI3/eBRestarter.Desktop.WinUI3.csproj -c Release -p:Platform=x64 -p:PublishProfile= -r win-x64 --self-contained
  ```
- **License files:** Include `LICENSE`, `NOTICE`, `THIRD-PARTY-NOTICES.txt` and the `licenses` folder. Publishing places them next to the exe. Never distribute the app without them.
- **Microsoft license terms:** Users have to accept the terms in [dotnet-library](licenses/dotnet-library), [windows-app-sdk](licenses/windows-app-sdk), [windows-sdk](licenses/windows-sdk) and [visual-cpp-redistributable](licenses/visual-cpp-redistributable) before the installation.
- **Visual C++ runtime:** `SkiaSharp.Views.WinUI.Native.dll` needs it. Only licensed Visual Studio users may distribute `vc_redist.x64.exe`. It has to be at least as new as the MSVC version used to build the native files.
- **Signature:** The update function only starts files with a valid signature from a certificate that Windows trusts. It deletes all others. Sign the installer and attach it to the GitHub release as the only `.exe` file; the update function ignores `.msi` files. The download has to come from GitHub, also after all redirects, and gives up when the server sends no data for 60 seconds. From the signature check until Setup has ended, the app keeps the file open, so no other program can replace it in between; afterwards it deletes the download folder. The app is still running when Setup starts, so Setup has to ask the user to close it. Setup remembers whether eBRestarter was running and starts it again after the installation, and also when the user cancels Setup after closing the app, so the agent keeps working. The app only exits by itself when Setup ends with exit code 0; after a Setup that was cancelled at the prompt or failed, it stays open and reports that the update was not installed. A repository without any release counts as up to date, any other failed check shows an error.
- **Tab Restarter:** Releases do not include the extension yet. The app expects it in the `TabRestarterExtension` folder next to the exe and copies it to `%AppData%` when the options are opened. Later calls copy only new or changed files and remove the files that the extension no longer contains, so an app update brings its extension along; the deployed `tab_restarter_config.json` with the user's settings stays.

---
*Disclaimer: eBRestarter is an unofficial tool and is not affiliated with eBesucher or TurboAd GmbH.*
