#Requires -Version 7.4
<#
.SYNOPSIS
    Builds, packs and checks both delivery variants of KeyboardSwitcher for Windows x64 (DEP-1, DEP-2, DEP-3).
.DESCRIPTION
    Everything is built below artifacts/release-build, so the usual bin and obj folders stay as they are. The checks
    run on the unpacked archives. The archives and SHA256SUMS.txt come to the output folder only if all checks pass.
    The script never starts the program. See doc/release.md.
.PARAMETER Version
    The version of the release, for example 0.1.0.
.PARAMETER OutputPath
    The folder for the archives. The default is artifacts/release/<version>.
.EXAMPLE
    pwsh -NoProfile -File eng/Build-Release.ps1 -Version 0.1.0
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [ValidatePattern('^(0|[1-9]\d{0,3})(\.(0|[1-9]\d{0,3})){2}$', ErrorMessage = "'{0}' is not a version such as 0.1.0.")]
    [string]$Version,
    [string]$OutputPath
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $false

$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$runtime = 'win-x64'
$program = 'KeyboardSwitcher'
$buildRoot = Join-Path $root 'artifacts/release-build'
$variants = @(
    [pscustomobject]@{ Name = 'self-contained'; SelfContained = $true }
    [pscustomobject]@{ Name = 'framework-dependent'; SelfContained = $false }
)

function Get-RelativeFile([string]$Folder) {
    Get-ChildItem -LiteralPath $Folder -Recurse -File -Force |
        ForEach-Object { [IO.Path]::GetRelativePath($Folder, $_.FullName).Replace('\', '/') }
}

function Read-Json([string]$Path) { Get-Content -LiteralPath $Path -Raw | ConvertFrom-Json -AsHashtable }

function Publish-Variant($Variant, [string]$Folder, [string]$Revision) {
    # A locked restore cannot change the lock files. A CI build replaces the paths of this computer in the files.
    $arguments = @(
        'publish', (Join-Path $root "src/$program.App/$program.App.csproj")
        '--configuration', 'Release', '--runtime', $runtime, '--self-contained', "$($Variant.SelfContained)".ToLowerInvariant()
        '--artifacts-path', (Join-Path $buildRoot "$($Variant.Name)/build"), '--output', $Folder
        '--disable-build-servers', '--nologo', '--verbosity', 'minimal'
        "-p:Version=$Version", "-p:SourceRevisionId=$Revision"
        '-p:RestoreLockedMode=true', '-p:ContinuousIntegrationBuild=true'
        '-p:PublishDocumentationFiles=false', '-p:CopyOutputSymbolsToPublishDirectory=false', '-p:PublishReferencesSymbols=false'
    )
    & dotnet @arguments | Out-Host
    if ($LASTEXITCODE -ne 0) { throw "dotnet publish of the variant $($Variant.Name) failed with exit code $LASTEXITCODE." }
}

# Reads what the licence of a package asks for from the package itself.
function Get-PackageNotice([string]$Id, [string]$PackageVersion, [string]$Folder) {
    $metadata = ([xml](Get-Content -LiteralPath (Join-Path $Folder "$($Id.ToLowerInvariant()).nuspec") -Raw)).SelectSingleNode("/*/*[local-name()='metadata']")
    $read = { param($name) $node = $metadata.SelectSingleNode("*[local-name()='$name']"); if ($node) { $node.InnerText.Trim() } else { '' } }
    $licenseNode = $metadata.SelectSingleNode("*[local-name()='license']")
    if (-not $licenseNode -or $licenseNode.GetAttribute('type') -ne 'expression' -or $licenseNode.InnerText -notin 'MIT', 'Apache-2.0') {
        throw "The licence of the package $Id $PackageVersion is not known to this script. Check that it may be shipped."
    }

    $files = Get-ChildItem -LiteralPath $Folder -File
    [pscustomobject]@{
        Name = "$Id $PackageVersion"; License = $licenseNode.InnerText; Authors = & $read 'authors'
        Copyright = & $read 'copyright'; Url = & $read 'projectUrl'
        LicenseFile = $files | Where-Object Name -Match '^licen[sc]e(\.(txt|md))?$' | Select-Object -First 1
        NoticeFile = $files | Where-Object Name -Match '^(third-?party-?notices|notice)(\.(txt|md))?$' | Select-Object -First 1
    }
}

function Get-ShippedPackage([string]$Folder, [string]$PackageRoot) {
    $dependencies = Read-Json (Join-Path $Folder "$program.deps.json")
    $target = $dependencies.targets[$dependencies.runtimeTarget.name]
    foreach ($entry in $dependencies.libraries.GetEnumerator() | Sort-Object Key) {
        $files = $target[$entry.Key]
        if ($entry.Value.type -notin 'package', 'runtimepack' -or -not ($files.runtime -or $files.native -or $files.resources)) { continue }
        $id, $packageVersion = $entry.Key -split '/'
        $id = $id -replace '^runtimepack\.', ''
        Get-PackageNotice $id $packageVersion (Join-Path $PackageRoot "$($id.ToLowerInvariant())/$packageVersion")
    }
}

function Write-Notice($Variant, [string]$Folder, [object[]]$Packages, [object[]]$RuntimePacks) {
    $dotnetLicense = ($RuntimePacks | Where-Object Name -Like 'Microsoft.NETCore.App.Runtime.*').LicenseFile
    $apacheLicense = ($Packages | Where-Object { $_.License -eq 'Apache-2.0' -and $_.LicenseFile } | Select-Object -First 1).LicenseFile
    $texts = [ordered]@{}
    $add = {
        param([string]$Path, [string]$Title)
        $text = (Get-Content -LiteralPath $Path -Raw).Trim() -replace '\r?\n', "`r`n"
        if (-not $texts.Contains($text)) { $texts[$text] = [Collections.Generic.List[string]]::new() }
        $texts[$text].Add($Title)
    }

    $lines = [Collections.Generic.List[string]]::new()
    $lines.AddRange([string[]]@(
        "KeyboardSwitcher $Version contains the software of other authors that this file names. The licence of"
        'KeyboardSwitcher itself is in LICENSE. The sources and the licences of the language data are in data/README.md.', ''))
    $shipped = $Variant.SelfContained ? @($Packages) + @($RuntimePacks) : @($Packages)
    foreach ($package in $shipped) {
        $lines.AddRange([string[]]@($package.Name, "  Licence: $($package.License)", "  Authors: $($package.Authors)"))
        if ($package.Copyright) { $lines.Add("  $($package.Copyright)") }
        $lines.AddRange([string[]]@("  $($package.Url)", ''))
        # Some packages name a standard licence and have no file with its text.
        $license = $package.LicenseFile
        if (-not $license) {
            $license = if ($package.License -eq 'Apache-2.0') { $apacheLicense } elseif ($package.Name -like 'Microsoft.Extensions.*') { $dotnetLicense }
        }
        if (-not $license) { throw "No text of the licence of $($package.Name) was found." }
        & $add $license.FullName "Licence of $($package.Name)"
        if ($package.NoticeFile) { & $add $package.NoticeFile.FullName "Notices of $($package.Name)" }
    }

    $lines.AddRange([string[]]@('.NET application host, a part of KeyboardSwitcher.exe', '  Licence: MIT', '  Authors: Microsoft', '  https://dot.net/', ''))
    & $add $dotnetLicense.FullName 'Licence of the .NET application host'
    if ($Variant.SelfContained) {
        # https://github.com/dotnet/core/blob/main/license-information-windows.md
        $lines.AddRange([string[]]@(
            'Some files of .NET have other licences than MIT:'
            '  .NET Library License: coreclr.dll, PresentationNative_cor3.dll, vcruntime140_cor3.dll, wpfgfx_cor3.dll and'
            '  Microsoft.DiaSymReader.Native.amd64.dll. You may use these files only under its terms, see the text below.'
            '  Windows SDK License: D3DCompiler_47_cor3.dll, see https://learn.microsoft.com/legal/windows-sdk/license', ''))
        $libraryLicense = Join-Path (Split-Path (Get-Command dotnet -CommandType Application | Select-Object -First 1).Source) 'LICENSE.txt'
        if (-not (Test-Path $libraryLicense) -or -not (Select-String -LiteralPath $libraryLicense -SimpleMatch 'MICROSOFT .NET LIBRARY' -Quiet)) {
            throw 'The .NET SDK has no LICENSE.txt with the .NET Library License.'
        }
        & $add $libraryLicense '.NET Library License'
        # The package of the desktop runtime does not have the notices of its sources. These are of the tag v11.0.1.
        & $add (Join-Path $PSScriptRoot 'notices/wpf.txt') 'Notices of WPF, https://github.com/dotnet/wpf'
        & $add (Join-Path $PSScriptRoot 'notices/winforms.txt') 'Notices of Windows Forms, https://github.com/dotnet/winforms'
    }

    foreach ($text in $texts.GetEnumerator()) {
        $lines.AddRange([string[]]@(('=' * 100), ($text.Value -join "`r`n"), ('=' * 100), '', $text.Key, ''))
    }
    [IO.File]::WriteAllLines((Join-Path $Folder 'THIRD-PARTY-NOTICES.txt'), $lines)
}

# Returns the problems of an unpacked archive.
function Get-ReleaseProblem($Variant, [string]$Folder, [string]$Revision) {
    $files = @(Get-RelativeFile $Folder)
    $dependencies = Read-Json (Join-Path $Folder "$program.deps.json")
    $fromPackages = foreach ($library in $dependencies.targets[$dependencies.runtimeTarget.name].Values) {
        foreach ($kind in 'runtime', 'native') { if ($library[$kind]) { $library[$kind].Keys | Split-Path -Leaf } }
        if ($library['resources']) { foreach ($resource in $library.resources.GetEnumerator()) { "$($resource.Value.locale)/$(Split-Path -Leaf $resource.Key)" } }
    }
    # Every other file must be in one of these lists, so that nothing comes into a release by chance.
    $data = Join-Path $root 'data'
    $expected = @(
        "$program.exe", "$program.deps.json", "$program.runtimeconfig.json", 'LICENSE', 'THIRD-PARTY-NOTICES.txt', "ru/$program.resources.dll"
        Get-RelativeFile $data | Where-Object { $_ -match '^(README\.md|[^/]+\.dat|licenses/.+|sounds/.+)$' } | ForEach-Object { "data/$_" }
    ) + @($fromPackages) | Sort-Object -Unique
    # The package of the desktop runtime does not list its translations.
    if ($Variant.SelfContained) {
        $expected += $files | Where-Object { $_ -match '^ru/(.+)\.resources\.dll$' -and "$($Matches[1]).dll" -in $fromPackages }
        $expected = $expected | Sort-Object -Unique
    }
    foreach ($difference in Compare-Object $expected $files) {
        ($difference.SideIndicator -eq '<=' ? 'Missing file: ' : 'Unexpected file: ') + $difference.InputObject
    }
    $files | Where-Object { $_ -match '\.(pdb|xml|log|tsv|cs|resx)$|(^|/)(logs/|settings[^/]*\.json)|Tests|DictionaryBuilder|TestWindow|xunit' } |
        ForEach-Object { "Unwanted file: $_" }

    foreach ($name in "$program.exe", "$program.dll", "$program.Core.dll", "$program.Windows.dll") {
        $information = [Diagnostics.FileVersionInfo]::GetVersionInfo((Join-Path $Folder $name))
        if ($information.FileVersion -ne "$Version.0") { "$name has the file version $($information.FileVersion)." }
        if ($information.ProductVersion -ne "$Version+$Revision") { "$name has the product version $($information.ProductVersion)." }
        # The log and the telemetry show this one.
        if ($name -like '*.dll') {
            $assemblyVersion = [Reflection.AssemblyName]::GetAssemblyName((Join-Path $Folder $name)).Version
            if ("$assemblyVersion" -ne "$Version.0") { "$name has the assembly version $assemblyVersion." }
        }
    }

    $runtimeFiles = 'coreclr.dll', 'hostfxr.dll', 'hostpolicy.dll', 'System.Private.CoreLib.dll', 'PresentationFramework.dll', 'WindowsBase.dll', 'wpfgfx_cor3.dll'
    $options = (Read-Json (Join-Path $Folder "$program.runtimeconfig.json")).runtimeOptions
    $key = $Variant.SelfContained ? 'includedFrameworks' : 'framework(s)'
    $frameworks = @(if ($Variant.SelfContained) { $options['includedFrameworks'] } else { $options['framework']; $options['frameworks'] }) | Where-Object { $_ }
    if (-not ($frameworks | Where-Object { $_.name -eq 'Microsoft.WindowsDesktop.App' -and $_.version -like '11.*' })) {
        "$program.runtimeconfig.json has no Microsoft.WindowsDesktop.App 11 in $key."
    }
    if ($Variant.SelfContained) {
        $runtimeFiles | Where-Object { $_ -notin $files } | ForEach-Object { "Missing file of .NET: $_" }
    }
    else {
        if ($options['includedFrameworks']) { "$program.runtimeconfig.json has includedFrameworks." }
        $runtimeFiles | Where-Object { $_ -in $files } | ForEach-Object { "Unexpected file of .NET: $_" }
    }

    # Latin-1 keeps every byte as one character, so a text search finds UTF-8 and UTF-16 alike.
    $latin1 = [Text.Encoding]::Latin1
    $private = foreach ($path in @($env:USERPROFILE, $root) | Where-Object { $_ }) {
        foreach ($form in $path, $path.Replace('\', '/'), $path.Replace('\', '\\')) {
            $latin1.GetString([Text.Encoding]::UTF8.GetBytes($form))
            $latin1.GetString([Text.Encoding]::Unicode.GetBytes($form))
        }
    }
    foreach ($file in $files) {
        $content = $latin1.GetString([IO.File]::ReadAllBytes((Join-Path $Folder $file)))
        if ($private | Where-Object { $content.Contains($_, [StringComparison]::OrdinalIgnoreCase) }) { "A path of this computer is in $file." }
    }
}

try {
    $commit = git -C $root rev-parse HEAD
    if ($LASTEXITCODE -ne 0) { throw 'git cannot read the commit.' }
    $changes = @(git -C $root status --porcelain)
    if ($LASTEXITCODE -ne 0) { throw 'git cannot read the state of the working tree.' }
    $revision = $commit
    if ($changes) {
        $revision = "$commit.modified"
        Write-Warning "The working tree has $($changes.Count) uncommitted changes. Do not publish this build: its commit does not describe its content."
    }

    $OutputPath = $OutputPath ? $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputPath) : (Join-Path $root "artifacts/release/$Version")
    $null = New-Item -ItemType Directory -Force $OutputPath
    $sums = Join-Path $OutputPath 'SHA256SUMS.txt'
    $archives = $variants | ForEach-Object { "$program-$Version-$runtime-$($_.Name).zip" }
    # A failed run must not leave the files of an earlier one, which look like its result.
    @($sums) + @($archives | ForEach-Object { Join-Path $OutputPath $_ }) | Where-Object { Test-Path -LiteralPath $_ } | Remove-Item
    if (Test-Path $buildRoot) { Remove-Item $buildRoot -Recurse -Force }

    foreach ($variant in $variants) {
        Write-Host "== $($variant.Name)"
        Publish-Variant $variant (Join-Path $buildRoot "$($variant.Name)/$program") $revision
    }

    $packageRoot = (dotnet nuget locals global-packages --list) -replace '^global-packages:\s*', ''
    if ($LASTEXITCODE -ne 0) { throw 'dotnet cannot tell the folder of the packages.' }
    # Only the self-contained variant uses the runtime packs, but the text of the .NET licence is needed for both.
    $runtimePacks = @(Get-ShippedPackage (Join-Path $buildRoot "self-contained/$program") $packageRoot | Where-Object Name -Like 'Microsoft.*.App.Runtime.*')

    $problems = foreach ($variant in $variants) {
        $folder = Join-Path $buildRoot "$($variant.Name)/$program"
        $packages = @(Get-ShippedPackage $folder $packageRoot | Where-Object Name -NotLike 'Microsoft.*.App.Runtime.*')
        Write-Notice $variant $folder $packages $runtimePacks
        $archive = Join-Path $buildRoot "$program-$Version-$runtime-$($variant.Name).zip"
        [IO.Compression.ZipFile]::CreateFromDirectory($folder, $archive, [IO.Compression.CompressionLevel]::SmallestSize, $true)

        $unpacked = Join-Path $buildRoot "$($variant.Name)/unpacked"
        [IO.Compression.ZipFile]::ExtractToDirectory($archive, $unpacked)
        if ((Get-ChildItem $unpacked -Force).Name -ne $program) { "$($variant.Name): The archive must have the one top folder $program." }
        Get-ReleaseProblem $variant (Join-Path $unpacked $program) $revision | ForEach-Object { "$($variant.Name): $_" }
    }
    if ($problems) { throw "The release is not correct:`n  $($problems -join "`n  ")" }

    foreach ($archive in $archives) { Move-Item (Join-Path $buildRoot $archive) $OutputPath }
    $lines = foreach ($archive in $archives) { "$((Get-FileHash (Join-Path $OutputPath $archive) -Algorithm SHA256).Hash.ToLowerInvariant())  $archive" }
    [IO.File]::WriteAllText($sums, ($lines -join "`n") + "`n")

    Write-Host "`nKeyboardSwitcher $Version, commit $revision. All checks passed."
    foreach ($variant in $variants) {
        $size = (Get-ChildItem (Join-Path $buildRoot "$($variant.Name)/$program") -Recurse -File | Measure-Object Length -Sum)
        $archive = Get-Item (Join-Path $OutputPath "$program-$Version-$runtime-$($variant.Name).zip")
        Write-Host ('{0}: {1:N1} MB, unpacked {2:N1} MB in {3} files' -f $archive.Name, ($archive.Length / 1MB), ($size.Sum / 1MB), $size.Count)
    }
    Write-Host "Folder: $OutputPath"
    exit 0
}
catch {
    [Console]::Error.WriteLine("The release was not built. $($_.Exception.Message)")
    exit 1
}
