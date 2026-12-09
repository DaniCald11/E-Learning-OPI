# Schedule a daily backup in the current Windows user session.
[CmdletBinding()]
param([datetime]$At = [datetime]::Today.AddHours(20))
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$python = (Get-Command py.exe -ErrorAction Stop).Source
$name = 'Coach Inmobiliario - Respaldo SQL local'
$scriptPath = Join-Path $PSScriptRoot 'sql-backup.py'
$action = New-ScheduledTaskAction -Execute $python -Argument ('"{0}" backup' -f $scriptPath) -WorkingDirectory $root
$trigger = New-ScheduledTaskTrigger -Daily -At $At
$settings = New-ScheduledTaskSettingsSet -StartWhenAvailable -MultipleInstances IgnoreNew -RestartCount 3 -RestartInterval (New-TimeSpan -Minutes 15) -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries
$principal = New-ScheduledTaskPrincipal -UserId ([Security.Principal.WindowsIdentity]::GetCurrent().Name) -LogonType Interactive -RunLevel Limited
$old = Get-ScheduledTask -TaskName $name -ErrorAction SilentlyContinue
if ($old -and ($old.Actions.WorkingDirectory -ne $root -or $old.Actions.Arguments -ne $action.Arguments)) {
    throw 'Ya existe una tarea con ese nombre para otro comando.'
}
Register-ScheduledTask -TaskName $name -Action $action -Trigger $trigger -Settings $settings -Principal $principal -Force | Out-Null
Get-ScheduledTaskInfo -TaskName $name | Select-Object TaskName, NextRunTime, LastTaskResult
