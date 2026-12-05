param([string]$ExecutablePath = (Join-Path $PSScriptRoot '../src/StarTrailStudio.App/bin/Release/net10.0-windows/StarTrailStudio.exe'))
$ErrorActionPreference = 'Stop'
$exe = (Resolve-Path -LiteralPath $ExecutablePath).Path
$icon = (Resolve-Path -LiteralPath (Join-Path (Split-Path $exe) 'Resources/Icons/startrails-project.ico')).Path
$classes = 'HKCU:\Software\Classes'
$progId = 'StarTrailStudio.Project'
foreach ($key in @("$classes\.stproj", "$classes\$progId", "$classes\$progId\DefaultIcon", "$classes\$progId\shell\open\command", "$classes\.stproj\OpenWithProgids")) {
    New-Item -Path $key -Force | Out-Null
}
Set-Item -LiteralPath "$classes\.stproj" -Value $progId
Set-Item -LiteralPath "$classes\$progId" -Value 'StarTrail Studio Project'
Set-Item -LiteralPath "$classes\$progId\DefaultIcon" -Value ('"' + $icon + '",0')
Set-Item -LiteralPath "$classes\$progId\shell\open\command" -Value ('"' + $exe + '" "%1"')
New-ItemProperty -LiteralPath "$classes\.stproj\OpenWithProgids" -Name $progId -PropertyType String -Value '' -Force | Out-Null
Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public static class ProjectAssociationNotification {
    [DllImport("shell32.dll")]
    public static extern void SHChangeNotify(uint eventId, uint flags, IntPtr item1, IntPtr item2);
}
'@
[ProjectAssociationNotification]::SHChangeNotify(0x08000000, 0, [IntPtr]::Zero, [IntPtr]::Zero)
Write-Output "Registered .stproj for the current user: $exe"
Get-Item -LiteralPath "$classes\$progId\DefaultIcon", "$classes\$progId\shell\open\command" | Select-Object Name, Property
