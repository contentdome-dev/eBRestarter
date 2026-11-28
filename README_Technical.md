# eBRestarter

**A robust, automated orchestration tool for the eBesucher Surfbar, built with Hexagonal (Ports and Adapters) Architecture, DDD principles, and WinUI 3.**

![eBRestarter Main Window](assets/hero_image.png)

## Overview

eBRestarter is a desktop application designed to ensure continuous, stable operation of the eBesucher Surfbar by automating browser restarts, managing system resources, and clearing cache/cookies. 

This project was built to demonstrate professional-level competency in modern C# development, showcasing **Clean Architecture**, **Domain-Driven Design (DDD)**, and **SOLID principles** within a Windows desktop environment.

## Architecture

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
            UseCases[Use cases and application services]
            Ports[Driven ports]
        end
        Domain[Domain: settings records, policies, schedule rules]
    end

    subgraph Infrastructure [eBRestarter.Infrastructure - driven adapters]
        Adapters[Browsers, Windows, settings file, eBesucher API, GitHub update]
    end

    Views --> ViewModels
    UiServices -. implements .-> UiContracts
    ViewModels --> UseCases
    UseCases --> Domain
    UseCases --> Ports
    Adapters -. implements .-> Ports
```

| Project | Responsibility |
|---|---|
| `eBRestarter.Core/Domain` | Immutable settings snapshots (`AppConfig`, `BrowserSettings`, `ComputerRestartSettings`, `GeneralSettings`) and domain rules (username policy, cleanup schedule). No dependencies. |
| `eBRestarter.Core/Application` | Use cases and application services (restarter cycle, cleanup, computer restart, API account, browser catalog, settings store) plus the driven ports they need. No OS access. |
| `eBRestarter.Infrastructure` | Adapters for the driven ports: browsers, processes, registry, file system, settings file, eBesucher API, GitHub update, FluentValidation. Also the DI registrations of core and infrastructure. |
| `eBRestarter.Presentation` | ViewModels and the contracts of the UI services (`IDialogService`, `IUiDispatcher`, `ILocalizationProvider` ...). Targets plain `net11.0` without WinUI, so ViewModels are unit-testable. |
| `eBRestarter.Desktop.WinUI3` | XAML views and the WinUI implementations of the UI services. `App.xaml.cs` and `BehavioralComponents/Extensions/DependencyInjection/` form the composition root, the only place that references the infrastructure. |

### Folder structure: feature slices with classification

The structure combines two axes:

- **Feature slices on top** (`Api`, `AutoLogon`, `Browsers`, `Cleanup`, `ComputerRestart`, `RestartCycle`, `Settings`, `SystemInfo`, `Update`, plus `Platform` for OS abstractions shared by several features and `Common` for cross-cutting concerns). Everything that belongs to a feature lives in one place.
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

## Tech Stack

- **Framework:** .NET 11.0
- **UI:** WinUI 3 (Windows App SDK), CommunityToolkit.Mvvm, LiveChartsCore
- **Hosting:** `Microsoft.Extensions.Hosting` (dependency injection, logging), Serilog file sink
- **Validation:** FluentValidation (behind the `IRequestValidator<T>` port)
- **HTTP:** `IHttpClientFactory` with the standard resilience pipeline, RestSharp for the eBesucher API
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

- **Architecture tests** (`ArchitectureTests/`) check the classification rules described above and the dependency rules on the compiled assemblies: the domain depends on nothing, the application neither on infrastructure nor on OS APIs, ViewModels only use application services and never a driven port (any application interface the infrastructure implements), and only the composition root of the WinUI project references the infrastructure. A composition test builds the real DI container with `ValidateOnBuild`.
- **ViewModel tests** run without WinUI thanks to the presentation project; `ImmediateUiDispatcher` replaces the UI thread.
- Time-based logic uses `FakeTimeProvider`, the restarter cycle is tested with substituted phase handlers.

## Features

- **Automated Browser Orchestration:** Starts, monitors and closes the surf browser (Chrome, Edge, Brave, Vivaldi, Firefox) in its own profile.
- **System Cleanup:** Clears cache and cookies of the eBRestarter browser profile on a configurable schedule.
- **Process Monitoring:** Detects when the surf browser was closed and restarts it after a cooldown.
- **OS Integration:** Manages Windows Auto-Logon, autostart and scheduled computer restarts.
- **API Integration & Analytics:** Connects to the eBesucher REST API to fetch and visualize earning statistics, network traffic and IP information.

---
*Disclaimer: eBRestarter is an unofficial tool and is not affiliated with TurboAd GmbH.*
