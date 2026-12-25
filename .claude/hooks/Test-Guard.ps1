<#
.SYNOPSIS
    Test cases of the guard rules. Exit code 1 when a case fails. Forbidden samples are built from parts, so that
    this file does not trigger the rules itself.
#>
$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'Guard.psm1') -Force
$script:failed = 0; $script:count = 0

function Assert-Decision([string]$Name, [string]$Expected, [object[]]$Findings) {
    $script:count++
    $actual = if (@($Findings | Where-Object Decision -eq 'deny')) { 'deny' } elseif (@($Findings | Where-Object { $_ })) { 'ask' } else { 'allow' }
    if ($actual -ne $Expected) { $script:failed++; Write-Host "FAIL $Name`: expected $Expected, got $actual" }
}
function Line([string]$Path, [string]$Text) { [pscustomobject]@{ Path = $Path; Number = 1; Text = $Text } }

$commands = @(
    @('git push origin main', 'allow'), @('git push --force origin main', 'allow'), @('git push -f', 'allow'),
    @('git commit -F msg.txt', 'allow'), @('git commit -m "explain --no-verify"', 'allow'), @('git push -n', 'allow'),
    @("git commit -F - <<'X'`n- Explain --no-verify`nX", 'allow'), @('git log -n 3', 'allow'),
    @('git commit --no-verify -m x', 'deny'), @('git commit -nm x', 'deny'), @('git push --no-verify', 'deny'),
    @('git -C . commit -n', 'deny'), @('cd src && git commit --amend --no-verify', 'deny'),
    @('gh pr merge 5 --auto --squash', 'allow'), @('gh pr view 5', 'allow'), @('gh pr merge 5 --disable-auto', 'allow'),
    @('gh pr merge 5 --squash', 'deny'), @('gh pr merge 5 --auto --admin', 'deny'),
    @('gh api -X PUT repos/o/r/pulls/5/merge', 'deny'), @('gh api repos/o/r/pulls/5', 'allow'))
foreach ($case in $commands) { Assert-Decision $case[0] $case[1] @(Get-CommandFinding $case[0]) }

$commits = @(@('git add . && git commit -F m', $true), @('git -c a=b commit', $true), @('git commit-tree x', $false), @('echo "git commit"', $false))
foreach ($case in $commits) {
    $script:count++
    if ((Test-IsCommit $case[0]) -ne $case[1]) { $script:failed++; Write-Host "FAIL commit detection: $($case[0])" }
}

$files = @(
    @('doc/PRD.md', 'ask'), @('.claude\hooks\Guard.psm1', 'ask'), @('.claude/settings.json', 'ask'),
    @('.github/workflows/ci.yml', 'ask'), @('src/KeyboardSwitcher.QualityTests/thresholds.json', 'ask'),
    @('README.md', 'allow'), @('src/KeyboardSwitcher.Core/A.cs', 'allow'), @('..\other\doc\PRD.md', 'allow'))
foreach ($case in $files) { Assert-Decision $case[0] $case[1] @(Get-ProtectedFileFinding $case[0]) }

$at = '@'
$content = @(
    @('a.md', ('C:\' + 'Users\someone\x'), 'deny'), @('a.md', ('/c/' + 'Users/someone'), 'deny'),
    @('a.md', 'C:\Users\<name>\x', 'allow'), @('a.md', "write to me${at}mail.com", 'deny'),
    @('a.md', "me${at}example.com 1+a${at}users.noreply.github.com", 'allow'), @('data/ru/LICENSE', "me${at}mail.com", 'allow'),
    @('a.json', ('ghp' + '_' + 'a' * 30), 'deny'), @('data/x.txt', ('ghp' + '_' + 'a' * 30), 'deny'),
    @('a.md', 'made by secretuser today', 'deny'), @('a.md', 'secretusers are fine', 'allow'), @('data/en.txt', 'secretuser', 'allow'),
    @('T.cs', ('[Fact(Sk' + 'ip = "x")]'), 'ask'), @('T.cs', 'items.Skip(1);', 'allow'),
    @('T.cs', ('#pragma warning ' + 'disable CA1'), 'ask'), @('T.cs', ('catch (Exception) ' + '{ }'), 'ask'),
    @('T.cs', 'catch (IOException e) { Log(e); }', 'allow'), @('T.csproj', ('<No' + 'Warn>CA1</NoWarn>'), 'ask'),
    @('.editorconfig', ('dotnet_diagnostic.CA1.severity = ' + 'none'), 'ask'), @('a.md', ('<No' + 'Warn>'), 'allow'))
foreach ($case in $content) { Assert-Decision "$($case[0]): $($case[1])" $case[2] @(Get-ContentFinding @(Line $case[0] $case[1]) @('secretuser')) }

$diff = @('diff --git a/A.cs b/A.cs', '--- a/A.cs', '+++ b/A.cs', '@@ -3,0 +4,4 @@', '+catch (Exception)', '+{', '+}', '+++i;')
$lines = @(ConvertFrom-Diff $diff)
Assert-Decision 'empty catch over several lines' 'ask' @(Get-ContentFinding $lines)
$script:count++
if ($lines[-1].Path -ne 'A.cs' -or $lines[-1].Number -ne 7 -or $lines[-1].Text -ne '++i;') { $script:failed++; Write-Host 'FAIL diff parsing' }

Write-Host "$script:count cases, $script:failed failed"
exit [int]($script:failed -gt 0)
