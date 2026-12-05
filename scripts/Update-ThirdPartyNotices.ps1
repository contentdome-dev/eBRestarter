<#
.SYNOPSIS
    Updates THIRD-PARTY-NOTICES.txt and the license texts in the "licenses" folder.

.DESCRIPTION
    Reads the lock file of the desktop app, assigns every shipped package to a component and copies
    the license and notice files from the NuGet cache. Run it after every package or .NET update
    and review the changes.

    The script stops at a package that belongs to no component or declares another license than its
    component. Check the license first, then update the list below.

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File scripts\Update-ThirdPartyNotices.ps1
#>
#Requires -Version 5.1
[CmdletBinding()]
param()

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$repositoryRoot = Split-Path $PSScriptRoot -Parent
$desktopProject = Join-Path $repositoryRoot 'eBRestarter.Desktop.WinUI3\eBRestarter.Desktop.WinUI3.csproj'
$lockFile = Join-Path $repositoryRoot 'eBRestarter.Desktop.WinUI3\packages.lock.json'
$licensesFolder = Join-Path $repositoryRoot 'licenses'
$noticesFile = Join-Path $repositoryRoot 'THIRD-PARTY-NOTICES.txt'

# These packages are only needed to build the app and are not shipped.
$buildOnlyPackages = @(
    'Microsoft.NET.ILLink.Tasks'
    'Microsoft.Windows.SDK.BuildTools'
    'Microsoft.Windows.SDK.BuildTools.MSIX'
)

$microsoftTerms = 'Not open source and not covered by the Apache License. Anyone who uses or ' +
    'distributes the app with these files must accept the Microsoft license terms.'

# A package belongs to the first component whose Pattern matches its name. If the component has a
# Repository, the package also has to come from there.
# KeepTexts: the license texts are not in the packages. They come from the Source and were added
# by hand, so the script leaves the folder unchanged.
$components = @(
    @{
        Name = '.NET Extensions'; Folder = 'dotnet-extensions'; KeepTexts = $true
        License = 'MIT'; Copyright = '.NET Foundation'
        Source = 'https://github.com/dotnet/extensions'
        Pattern = '^Microsoft\.Extensions\.(AmbientMetadata|Compliance|DependencyInjection\.AutoActivation|Diagnostics\.ExceptionSummarization|Http\.(Diagnostics|Resilience)|Resilience|Telemetry)\b'
    }
    @{
        Name = '.NET runtime and libraries'; Folder = 'dotnet'
        License = 'MIT'; Copyright = '.NET Foundation and Contributors'
        Source = 'https://github.com/dotnet/dotnet'
        Pattern = '^(Microsoft\.NETCore\.App\.Runtime|Microsoft\.Extensions|System)\.'
        Repository = '^https://github\.com/dotnet/(dotnet|runtime)$'
        Note = 'Two files of the .NET runtime have a different license, see ".NET Library" below.'
    }
    @{
        Name = '.NET Library'; Folder = 'dotnet-library'; KeepTexts = $true
        License = 'Microsoft Software License Terms'; Copyright = 'Microsoft Corporation'
        Source = 'https://dotnet.microsoft.com/dotnet_library_license.htm'
        Files = 'coreclr.dll, Microsoft.DiaSymReader.Native.amd64.dll'
        Note = "$microsoftTerms The files are part of the .NET runtime. Microsoft lists their license here: " +
            'https://github.com/dotnet/core/blob/main/license-information-windows.md'
    }
    @{
        Name = 'C#/WinRT'; Folder = 'cswinrt'; KeepTexts = $true
        License = 'MIT'; Copyright = 'Microsoft Corporation'
        Source = 'https://github.com/microsoft/CsWinRT'
        Files = 'WinRT.Runtime.dll'
    }
    @{
        Name = 'Windows SDK'; Folder = 'windows-sdk'; KeepTexts = $true
        License = 'Microsoft Software License Terms'; Copyright = 'Microsoft Corporation'
        Source = 'https://aka.ms/WinSDKLicenseURL'
        Files = 'Microsoft.Windows.SDK.NET.dll'
        Note = "$microsoftTerms The file is on Microsoft's list of files that may be distributed: " +
            'https://learn.microsoft.com/en-us/legal/windows-sdk/redist'
    }
    @{
        Name = 'Windows App SDK'; Folder = 'windows-app-sdk'
        License = 'Microsoft Software License Terms'; Copyright = 'Microsoft Corporation'
        Source = 'https://github.com/microsoft/WindowsAppSDK'
        Pattern = '^Microsoft\.(WindowsAppSDK(\.|$)|Windows\.AI\.)'
        Note = $microsoftTerms
    }
    @{
        Name = 'Microsoft Visual C++ Redistributable'; Folder = 'visual-cpp-redistributable'
        KeepTexts = $true
        License = 'Microsoft Software License Terms'; Copyright = 'Microsoft Corporation'
        Source = 'https://aka.ms/VCRedistLicense'
        Files = 'VC_redist.x64.exe (only in the installer)'
        Note = "$microsoftTerms Only licensed Visual Studio users may distribute the file: " +
            'https://learn.microsoft.com/en-us/cpp/windows/redistributing-visual-cpp-files'
    }
    @{
        Name = 'Inno Setup'; Folder = 'inno-setup'; KeepTexts = $true
        License = 'Inno Setup License'; Copyright = 'Jordan Russell and Martijn Laan'
        Source = 'https://jrsoftware.org/isinfo.php'
        Files = 'Installer and uninstaller'
    }
    @{
        Name = 'Microsoft Edge WebView2'; Folder = 'webview2'
        License = 'BSD-3-Clause'; Copyright = 'Microsoft Corporation'
        Source = 'https://aka.ms/webview'
        Pattern = '^Microsoft\.Web\.WebView2$'
    }
    @{
        Name = '.NET Community Toolkit'; Folder = 'dotnet-community-toolkit'
        License = 'MIT'; Copyright = '.NET Foundation and Contributors'
        Source = 'https://github.com/CommunityToolkit/dotnet'
        Pattern = '^CommunityToolkit\.(Common|Mvvm)$'
    }
    @{
        Name = 'Windows Community Toolkit'; Folder = 'windows-community-toolkit'
        License = 'MIT'; Copyright = '.NET Foundation and Contributors'
        Source = 'https://github.com/CommunityToolkit/Windows'
        Pattern = '^CommunityToolkit\.WinUI\.'
    }
    @{
        Name = 'XAML Behaviors for WinUI'; Folder = 'xaml-behaviors'; KeepTexts = $true
        License = 'MIT'; Copyright = 'Microsoft'
        Source = 'https://github.com/microsoft/XamlBehaviors'
        Pattern = '^Microsoft\.Xaml\.Behaviors\.'
    }
    @{
        Name = 'LiveCharts2'; Folder = 'livecharts2'; KeepTexts = $true
        License = 'MIT'; Copyright = 'Alberto Rodriguez Orozco'
        Source = 'https://github.com/beto-rodriguez/LiveCharts2'
        Pattern = '^LiveChartsCore(\.|$)'
    }
    @{
        Name = 'SkiaSharp and HarfBuzzSharp'; Folder = 'skiasharp'
        License = 'MIT'; Copyright = 'Xamarin, Inc. and Microsoft Corporation'
        Source = 'https://github.com/mono/SkiaSharp'
        Pattern = '^(SkiaSharp|HarfBuzzSharp)(\.|$)'
    }
    @{
        Name = 'FluentValidation'; Folder = 'fluentvalidation'; KeepTexts = $true
        License = 'Apache-2.0'; Copyright = 'Jeremy Skinner, .NET Foundation, and contributors'
        Source = 'https://github.com/FluentValidation/FluentValidation'
        Pattern = '^FluentValidation$'
    }
    @{
        Name = 'RestSharp'; Folder = 'restsharp'; KeepTexts = $true
        License = 'Apache-2.0'; Copyright = '.NET Foundation and Contributors'
        Source = 'https://github.com/restsharp/RestSharp'
        Pattern = '^RestSharp$'
    }
    @{
        Name = 'Serilog'; Folder = 'serilog'; KeepTexts = $true
        License = 'Apache-2.0'; Copyright = 'Serilog Contributors'
        Source = 'https://github.com/serilog'
        Pattern = '^Serilog(\.|$)'
    }
    @{
        Name = 'Polly'; Folder = 'polly'; KeepTexts = $true
        License = 'BSD-3-Clause'; Copyright = 'App vNext'
        Source = 'https://github.com/App-vNext/Polly'
        Pattern = '^Polly\.'
    }
    @{
        Name = 'Browser logos: Brave, Chrome, Edge, Firefox'; Folder = 'font-awesome'; KeepTexts = $true
        License = 'CC BY 4.0, https://creativecommons.org/licenses/by/4.0/'
        Copyright = 'Fonticons, Inc.'
        Source = 'https://fontawesome.com'
        Files = 'fa_brave.png, fa_chrome.png, fa_edge.png, fa_firefox.png'
        Note = 'Icons "brave", "chrome", "edge" and "firefox" from Font Awesome Free ' +
            '(https://fontawesome.com/license/free). Changes: new colors, converted to PNG.'
    }
    @{
        Name = 'Browser logo: Vivaldi'; Folder = 'vivaldi-logo'; KeepTexts = $true
        License = 'CC BY 4.0, https://creativecommons.org/licenses/by/4.0/'
        Copyright = 'Vivaldi Technologies'
        Source = 'https://vivaldi.com/press/'
        Files = 'si_vivaldi.png'
        Note = 'Vector file from Simple Icons (https://simpleicons.org). Changes: single color, ' +
            'converted to PNG.'
    }
)

function Add-WrappedText([Collections.Generic.List[string]] $Lines, [string] $Label, [string] $Text) {
    $line = $Label.PadRight(11)
    foreach ($word in $Text -split ' ') {
        if ($line.TrimEnd().Length + 1 + $word.Length -gt 100) {
            $Lines.Add($line.TrimEnd())
            $line = ' ' * 11
        }
        $line += "$word "
    }
    $Lines.Add($line.TrimEnd())
}

# Returns the license expression and the repository that the package declares, or empty strings.
function Get-PackageMetadata([string] $PackageFolder, [string] $PackageId) {
    $nuspec = [xml]::new()
    $nuspec.Load((Join-Path $PackageFolder "$PackageId.nuspec"))
    $license = $nuspec.SelectSingleNode("//*[local-name()='license'][@type='expression']")
    $repository = $nuspec.SelectSingleNode("//*[local-name()='repository']/@url")
    [pscustomobject]@{
        License = if ($license) { $license.InnerText.Trim() } else { '' }
        Repository = if ($repository) { $repository.Value } else { '' }
    }
}

# --- Packages -------------------------------------------------------------------------------------

$buildProperties = (& dotnet msbuild $desktopProject -nologo `
        '-getProperty:BundledNETCoreAppPackageVersion' '-getProperty:NuGetPackageRoot' |
        Out-String | ConvertFrom-Json).Properties
if (-not $buildProperties.NuGetPackageRoot) {
    throw 'The packages are not restored yet. Build the app first.'
}

$lock = Get-Content -LiteralPath $lockFile -Raw | ConvertFrom-Json
$packages = @(
    [pscustomobject]@{
        Id = 'Microsoft.NETCore.App.Runtime.win-x64'
        Version = $buildProperties.BundledNETCoreAppPackageVersion
    }
    foreach ($target in $lock.dependencies.PSObject.Properties) {
        foreach ($entry in $target.Value.PSObject.Properties) {
            if ($entry.Value.type -ne 'Project' -and $entry.Name -notin $buildOnlyPackages) {
                [pscustomobject]@{ Id = $entry.Name; Version = $entry.Value.resolved }
            }
        }
    }
) | Sort-Object Id, Version -Unique

foreach ($package in $packages) {
    $packagePath = "$($package.Id)\$($package.Version)".ToLowerInvariant()
    $packageFolder = Join-Path $buildProperties.NuGetPackageRoot $packagePath
    if (-not (Test-Path -LiteralPath $packageFolder)) {
        throw "$($package.Id) $($package.Version) is not in the NuGet cache. Publish the app once, self-contained."
    }
    $package | Add-Member Folder $packageFolder
    $metadata = Get-PackageMetadata $packageFolder $package.Id

    $component = $components |
        Where-Object { $_.ContainsKey('Pattern') -and $package.Id -match $_.Pattern } |
        Where-Object { -not $_['Repository'] -or $metadata.Repository -match $_.Repository } |
        Select-Object -First 1
    if (-not $component) {
        throw "$($package.Id) belongs to no component. Check its license, then add it to this script."
    }

    # A package without a license expression contains its license text, so the copied text shows changes.
    $isLicenseKnown = if ($metadata.License) { $metadata.License -eq $component.License } else { -not $component['KeepTexts'] }
    if (-not $isLicenseKnown) {
        throw "$($package.Id) $($package.Version) declares the license '$($metadata.License)' instead of '$($component.License)'. Check it, then update this script."
    }
    $component.Packages = @($component['Packages']) + $package | Where-Object { $_ }
}

# --- License texts --------------------------------------------------------------------------------

foreach ($component in $components) {
    $folder = Join-Path $licensesFolder $component.Folder

    if ($component.ContainsKey('Pattern') -and -not $component['Packages']) {
        Write-Warning "$($component.Name) is no longer used. Remove it from this script and delete $folder."
    }
    if ($component['KeepTexts']) {
        continue
    }

    $texts = @(foreach ($package in $component['Packages']) {
        foreach ($file in Get-ChildItem -LiteralPath $package.Folder -File) {
            if ($file.Name -match '^(license|notice|third-?party)') {
                [pscustomobject]@{
                    Package = $package.Id
                    Name = $file.Name
                    Path = $file.FullName
                    Hash = (Get-FileHash -LiteralPath $file.FullName).Hash
                }
            }
        }
    })

    # A package without a license text must not leave the folder empty: the texts are checked before anything is
    # replaced, and the new folder is built next to the old one.
    if (-not ($texts | Where-Object Name -Match 'license')) {
        throw "No license text was found for $($component.Name); $folder was left unchanged."
    }

    $staging = "$folder.new"
    if (Test-Path -LiteralPath $staging) {
        Remove-Item -LiteralPath $staging -Recurse
    }
    $null = New-Item -Path $staging -ItemType Directory

    # Identical texts are stored once. Different texts with the same name get the package as prefix.
    foreach ($sameName in $texts | Group-Object Name) {
        $variants = @($sameName.Group | Group-Object Hash)
        foreach ($variant in $variants) {
            $text = $variant.Group[0]
            $fileName = if ($variants.Count -eq 1) { $text.Name } else { "$($text.Package).$($text.Name)" }
            Copy-Item -LiteralPath $text.Path -Destination (Join-Path $staging $fileName)
        }
    }

    if (Test-Path -LiteralPath $folder) {
        Remove-Item -LiteralPath $folder -Recurse
    }
    Rename-Item -LiteralPath $staging -NewName (Split-Path -Leaf $folder)
}

# --- Overview -------------------------------------------------------------------------------------

$lines = [Collections.Generic.List[string]]::new()
$lines.AddRange([string[]]@(
        'eBRestarter: third-party notices'
        '================================'
        ''
        'eBRestarter is licensed under the Apache License 2.0 (see LICENSE). The components and images'
        'below belong to others and keep their own licenses. The full texts are in the "licenses" folder.'
        ''
        'Product names and logos such as eBesucher, Windows, Brave, Chrome, Edge, Firefox and Vivaldi'
        'belong to their owners. They only identify the products. The Apache License grants no rights to'
        'them.'
        ''
        'The image EVisitorAddOnInfo.png shows the eBesucher add-on. The rights to its logo and user'
        'interface belong to the operator of eBesucher, TurboAd GmbH. The Apache License does not cover'
        'this image.'
        ''
        'This file is generated by scripts/Update-ThirdPartyNotices.ps1. Do not edit it by hand.'
    ))

foreach ($component in $components) {
    $folder = Join-Path $licensesFolder $component.Folder
    $texts = @(Get-ChildItem -LiteralPath $folder -File -ErrorAction SilentlyContinue | Sort-Object Name)
    if (-not ($texts | Where-Object Name -Match 'license')) {
        throw "$folder contains no license text for $($component.Name)."
    }
    if ($texts | Select-String -SimpleMatch 'ENGINEERING PREVIEW' -List) {
        Write-Warning "$($component.Name): a package has a preview license that does not allow distribution. Update it before you publish a release."
    }

    $lines.AddRange([string[]]@('', '', $component.Name, ('-' * $component.Name.Length)))
    Add-WrappedText $lines 'License:' $component.License
    Add-WrappedText $lines 'Copyright:' $component.Copyright
    Add-WrappedText $lines 'Source:' $component.Source
    Add-WrappedText $lines 'Texts:' (($texts | ForEach-Object { "licenses/$($component.Folder)/$($_.Name)" }) -join ' ')
    if ($component['Files']) {
        Add-WrappedText $lines 'Files:' $component.Files
    }
    if ($component['Note']) {
        Add-WrappedText $lines 'Note:' $component.Note
    }
    $label = 'Packages:'
    foreach ($package in $component['Packages']) {
        $lines.Add("$($label.PadRight(11))$($package.Id) $($package.Version)")
        $label = ''
    }
}

[IO.File]::WriteAllText($noticesFile, ($lines -join "`r`n") + "`r`n")
Write-Host "$(@($packages).Count) packages in $($components.Count) components written to $noticesFile"
