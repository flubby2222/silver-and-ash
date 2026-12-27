function Test-ListFile {
    # True only for an exact, case-sensitive match with $ListFiles that is a plain file
    # (or missing) on both sides - a symlink or submodule under a list name is strict.
    # With -AnyMarkdown every plain *.md file counts as well.
    param([string]$Path, [string]$OldMode = '100644', [string]$NewMode = '100644', [switch]$AnyMarkdown)
    $plain = @('100644', '000000')
    $named = @($ListFiles | Where-Object { $_ -ceq $Path }).Count -eq 1
    if ($AnyMarkdown -and $Path.EndsWith('.md', [StringComparison]::Ordinal)) { $named = $true }
    return $named -and ($plain -contains $OldMode) -and ($plain -contains $NewMode)
}

            if ($fence) { $where += ' (code block)' }
