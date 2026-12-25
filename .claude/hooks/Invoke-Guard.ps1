<#
.SYNOPSIS
    PreToolUse hook: guards Git commands, commits and protected files. The rules are in Guard.psm1.
.DESCRIPTION
    Before a commit it checks every uncommitted change, because "git add" and "git commit" often share one command.
#>
$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [Text.Encoding]::UTF8
Import-Module (Join-Path $PSScriptRoot 'Guard.psm1')
$root = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path

function Write-Decision([string]$Decision, [string]$Reason) {
    @{ hookSpecificOutput = @{
            hookEventName = 'PreToolUse'; permissionDecision = $Decision; permissionDecisionReason = $Reason } } |
        ConvertTo-Json -Compress | Write-Output
    exit 0
}

function Get-ChangedLines {
    $diff = @(git -C $root -c core.quotepath=off -c core.safecrlf=false diff HEAD --unified=0 --no-color --no-ext-diff)
    ConvertFrom-Diff $diff
    foreach ($file in @(git -C $root -c core.quotepath=off ls-files --others --exclude-standard)) {
        $full = Join-Path $root $file
        if ((Get-Item -LiteralPath $full).Length -gt 1MB -or $file -match '\.(wav|ico|png|bin|gz|br)$') { continue }
        $content = @(Get-Content -LiteralPath $full)
        ConvertFrom-Diff (@("+++ b/$file", '@@ -0,0 +1 @@') + @($content | ForEach-Object { "+$_" }))
    }
}

function Test-Solution {
    $solution = Join-Path $root 'src/KeyboardSwitcher.slnx'
    $output = dotnet build $solution -v q -nologo -clp:ErrorsOnly 2>&1
    if ($LASTEXITCODE) { return "The build fails:`n" + (($output | Select-Object -Last 15) -join "`n") }

    $jobs = @(
        (Start-ThreadJob { $o = dotnet format $using:solution --no-restore --verify-no-changes 2>&1; if ($LASTEXITCODE) { "Formatting is wrong, run dotnet format:`n" + (($o | Select-Object -Last 8) -join "`n") } }),
        (Start-ThreadJob { Set-Location $using:root; $o = dotnet test --solution $using:solution --no-build 2>&1; if ($LASTEXITCODE) { "Tests fail:`n" + (($o | Select-Object -Last 25) -join "`n") } }))
    return ($jobs | Receive-Job -Wait -AutoRemoveJob) -join "`n"
}

$call = [Console]::In.ReadToEnd() | ConvertFrom-Json
$findings = @()
try {
    if ($call.tool_name -in 'Edit', 'Write') {
        $relative = [IO.Path]::GetRelativePath($root, $call.tool_input.file_path)
        $findings = @(Get-ProtectedFileFinding $relative)
    }
    else {
        $command = [string]$call.tool_input.command
        $findings = @(Get-CommandFinding $command)
        if (-not $findings -and (Test-IsCommit $command)) {
            $private = @($env:USERNAME, $env:COMPUTERNAME)
            $mail = git config --global user.email
            if ($mail) { $private += ($mail -split '@')[0] }
            $findings = @(Get-ContentFinding @(Get-ChangedLines) $private)

            $changed = @(git -C $root diff HEAD --name-only) + @(git -C $root ls-files --others --exclude-standard)
            if (-not ($findings | Where-Object Decision -eq 'deny') -and ($changed -match '^src/|^global\.json$|\.editorconfig$')) {
                $problem = Test-Solution
                if ($problem) { $findings += [pscustomobject]@{ Decision = 'deny'; Reason = $problem } }
            }
        }
    }
}
catch {
    Write-Decision 'deny' "The guard hook failed: $($_.Exception.Message) ($($_.InvocationInfo.ScriptLineNumber))"
}

if ($findings) {
    $decision = if ($findings | Where-Object Decision -eq 'deny') { 'deny' } else { 'ask' }
    Write-Decision $decision (($findings.Reason | Select-Object -Unique -First 20) -join "`n")
}
