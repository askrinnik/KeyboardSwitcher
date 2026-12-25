<#
.SYNOPSIS
    Rules of the project guard hooks. Pure functions, so that Test-Guard.ps1 can check them without a session.
#>
Set-StrictMode -Version Latest

$GitPrefix = '(?:^|[\s;&|(])git(?:\.exe)?(?:\s+(?:-C\s+(?:"[^"]*"|''[^'']*''|\S+)|-c\s+\S+|--?[\w-]+(?:=\S+)?))*\s+'

function New-Finding([string]$Decision, [string]$Reason) {
    [pscustomobject]@{ Decision = $Decision; Reason = $Reason }
}

<# Returns the command without here-documents and quoted text, so that messages are not read as options. #>
function Remove-QuotedText([string]$Command) {
    $text = $Command -replace '(?s)<<-?\s*([''"]?)(\w+)\1.*?\r?\n\2(?=\r?\n|$)', ''
    $text = $text -replace '(?s)@([''"])\r?\n.*?\r?\n\1@', ''
    return $text -replace '(?s)"(?:[^"\\]|\\.)*"|''[^'']*''', '""'
}

function Test-IsCommit([string]$Command) {
    return (Remove-QuotedText $Command) -match ($GitPrefix + 'commit(?![-\w])')
}

<# Finds commands that skip the checks. Direct and forced pushes are allowed on purpose. #>
function Get-CommandFinding([string]$Command) {
    $bare = Remove-QuotedText $Command
    if ($bare -match ($GitPrefix + '(?:commit|push|merge)\b[^;&|\r\n]*\s--no-verify\b') -or
        $bare -cmatch ($GitPrefix + 'commit\b[^;&|\r\n]*\s-[a-zA-Z]*n[a-zA-Z]*(?=\s|$)')) {
        New-Finding 'deny' 'Do not skip Git hooks (--no-verify). Fix the reported problem instead.'
    }
    foreach ($merge in [regex]::Matches($bare, '(?:^|[\s;&|(])gh(?:\.exe)?\s+pr\s+merge\b[^;&|\r\n]*')) {
        if ($merge.Value -match '\s--admin\b' -or $merge.Value -notmatch '\s--(?:auto|disable-auto)\b') {
            New-Finding 'deny' 'Merge only with "gh pr merge --auto --squash", so that GitHub waits for CI.'
        }
    }
    if ($bare -match '(?:^|[\s;&|(])gh(?:\.exe)?\s+api\b[^;|\r\n]*/pulls/\d+/merge\b') {
        New-Finding 'deny' 'Merge only with "gh pr merge --auto --squash", so that GitHub waits for CI.'
    }
}

<# Finds files whose change needs the decision of the repository owner. #>
function Get-ProtectedFileFinding([string]$RelativePath) {
    $path = $RelativePath -replace '\\', '/'
    $protected = @(
        @('^doc/PRD\.md$', 'the approved requirements'),
        @('^\.claude/(hooks/|settings\.json$)', 'the guard hooks or the project settings'),
        @('^\.github/workflows/', 'the CI checks'),
        @('^src/KeyboardSwitcher\.QualityTests/thresholds\.json$', 'the quality thresholds'))
    foreach ($rule in $protected) {
        if ($path -match $rule[0]) { New-Finding 'ask' "$path holds $($rule[1]). The owner confirms every change." }
    }
}

<#
Finds shortcuts and private data in added lines.
$Lines: objects with Path, Number and Text. $PrivateWords: values of this computer that must stay private.
#>
function Get-ContentFinding([object[]]$Lines, [string[]]$PrivateWords = @()) {
    foreach ($line in $Lines) {
        $path = $line.Path -replace '\\', '/'
        $where = "$path`:$($line.Number)"
        $text = $line.Text

        if ($text -match '\b(gh[pousr]_[A-Za-z0-9]{20,}|github_pat_\w{20,}|AKIA[0-9A-Z]{16}|sk-[A-Za-z0-9_-]{20,})' -or
            $text -match '-----BEGIN [A-Z ]*PRIVATE KEY-----') {
            New-Finding 'deny' "$where contains a key or a token."
        }
        # Word lists contain names, and licence texts contain the addresses of their authors.
        if ($path -notmatch '^data/|LICEN[CS]E') {
            if ($text -match '(?i)(?:[a-z]:[\\/]+|/[a-z]/)Users[\\/]+(?!Public\b|<|\$|%|\{)[\w.-]+') {
                New-Finding 'deny' "$where contains a path of a user profile."
            }
            foreach ($mail in [regex]::Matches($text, '[\w.+-]+@[\w-]+(?:\.[\w-]+)*\.[A-Za-z]{2,}')) {
                if ($mail.Value -notmatch '@users\.noreply\.github\.com$|@(?:[\w-]+\.)*example\.(?:com|org|net)$|noreply@') {
                    New-Finding 'deny' "$where contains an email address."
                }
            }
            foreach ($word in $PrivateWords) {
                if ($word -and $text -match "(?i)(?<!\w)$([regex]::Escape($word))(?!\w)") {
                    New-Finding 'deny' "$where contains a user name or another private value of this computer."
                }
            }
        }

        if ($path -match '\.cs$') {
            if ($text -match '\bSkip(?:When|Unless)?\s*=|\bAssert\.Skip') { New-Finding 'ask' "$where skips a test." }
            if ($text -match '#pragma\s+warning\s+disable|\bSuppressMessage\b') { New-Finding 'ask' "$where suppresses a warning." }
            if ($text -match '\bcatch\b[^{]*\{\s*\}') { New-Finding 'ask' "$where has an empty catch block." }
        }
        if ($path -match '\.(csproj|props|targets)$' -and $text -match '<(NoWarn|WarningsNotAsErrors)>|<TreatWarningsAsErrors>\s*false') {
            New-Finding 'ask' "$where weakens the compiler checks."
        }
        if ($path -match '(^|/)\.editorconfig$' -and $text -match 'severity\s*=\s*(none|silent)') {
            New-Finding 'ask' "$where turns off an analyzer rule."
        }
    }
}

<# Turns "git diff --unified=0" output into the objects for Get-ContentFinding. #>
function ConvertFrom-Diff([string[]]$Diff) {
    $path = ''; $number = 0; $inHunk = $false; $previous = $null
    foreach ($row in $Diff) {
        if ($row -match '^diff --git ') { $inHunk = $false; $previous = $null }
        elseif (-not $inHunk -and $row -match '^\+\+\+ (?:b/)?(.+?)\t?$') { $path = $Matches[1].Trim('"') }
        elseif ($row -match '^@@ -\S+ \+(\d+)') { $number = [int]$Matches[1]; $inHunk = $true; $previous = $null }
        elseif ($inHunk -and $row.StartsWith('+')) {
            $text = $row.Substring(1)
            [pscustomobject]@{ Path = $path; Number = $number; Text = $text }
            # A catch block that is empty over several lines.
            if ($path -match '\.cs$') {
                $joined = if ($previous) { "$previous $($text.Trim())" } else { $text.Trim() }
                if ($previous -and $joined -match '\bcatch\b[^{]*\{\s*\}$') {
                    [pscustomobject]@{ Path = $path; Number = $number; Text = $joined }
                }
                $previous = if ($joined -match '\bcatch\b[^{]*(\{\s*)?$') { $joined } else { $null }
            }
            $number++
        }
    }
}

Export-ModuleMember -Function Test-IsCommit, Get-CommandFinding, Get-ProtectedFileFinding, Get-ContentFinding, ConvertFrom-Diff
