[CmdletBinding()]
param()

# Remove entradas antigas do SlinkyNotes do menu "Abrir com" que não pertencem à
# associação do pacote MSIX atual:
#   - HKCU\Software\Classes\Applications\SlinkyNotes.exe (criado por builds avulsos)
#   - valores "SlinkyNotes.exe" e "SlinkyNotes" na OpenWithList de cada extensão
#   - valores com o AUMID do pacote SlinkyNotes na OpenWithList (entrada duplicada;
#     o app continua aparecendo pelo ProgId AppX* registrado no manifesto)
# A associação correta do pacote (HKCU\Software\Classes\<ext>\OpenWithProgids →
# AppX*) NÃO é tocada por este script.
#
# Uso: powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\scripts\Remove-StaleSlinkyNotesOpenWith.ps1

$ErrorActionPreference = 'Stop'
$removed = New-Object System.Collections.Generic.List[string]

$packageName = '46cebc95-b2f1-4e6a-819f-0227204d1c62'
$aumidPrefix = $null
$pkg = Get-AppxPackage -Name $packageName -ErrorAction SilentlyContinue
if ($pkg) { $aumidPrefix = $pkg.PackageFamilyName + '!' }

function Test-StaleSlinkyNotesValue([string]$value) {
    if ([string]::Equals($value, 'SlinkyNotes.exe', [StringComparison]::OrdinalIgnoreCase)) { return $true }
    if ([string]::Equals($value, 'SlinkyNotes', [StringComparison]::OrdinalIgnoreCase)) { return $true }
    if ($aumidPrefix -and $value.StartsWith($aumidPrefix, [StringComparison]::OrdinalIgnoreCase)) { return $true }
    return $false
}

$appKey = 'HKCU:\Software\Classes\Applications\SlinkyNotes.exe'
if (Test-Path $appKey) {
    Remove-Item -LiteralPath $appKey -Recurse -Force
    $removed.Add($appKey)
}

$fileExts = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\FileExts'
if (Test-Path $fileExts) {
    foreach ($extKey in Get-ChildItem -LiteralPath $fileExts) {
        $openWithList = Join-Path $extKey.PSPath 'OpenWithList'
        if (-not (Test-Path $openWithList)) { continue }

        $key = Get-Item -LiteralPath $openWithList
        $mru = $key.GetValue('MRUList', $null)
        $letters = @()

        foreach ($name in $key.GetValueNames()) {
            if ($name -eq 'MRUList') { continue }
            $value = [string]$key.GetValue($name)
            if (Test-StaleSlinkyNotesValue $value) {
                Remove-ItemProperty -LiteralPath $openWithList -Name $name
                $letters += $name
                $removed.Add("$($extKey.PSChildName): $name = $value")
            }
        }

        if ($letters.Count -gt 0 -and -not [string]::IsNullOrEmpty($mru)) {
            $newMru = -join ($mru.ToCharArray() | Where-Object { $letters -notcontains ([string]$_) })
            Set-ItemProperty -LiteralPath $openWithList -Name 'MRUList' -Value $newMru
        }
    }
}

if ($removed.Count -eq 0) {
    Write-Host 'Nenhuma entrada antiga do SlinkyNotes encontrada em "Abrir com".'
} else {
    Write-Host 'Entradas antigas removidas:'
    $removed | ForEach-Object { Write-Host " - $_" }
}
