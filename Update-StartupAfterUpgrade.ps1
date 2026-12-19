param([Parameter(Mandatory=$true)][ValidatePattern('^Launcher[0-9]+\.exe$')][string]$Release)
$ErrorActionPreference='Stop'
$name='wan&minihp_desktop_better'
$key='HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
$value=(Get-Item -LiteralPath $key).GetValue($name)
if (!$value) { return }
$newFile=Get-Item -LiteralPath (Join-Path $PSScriptRoot $Release)
$oldPath=$value.Trim('"')
if ([IO.Path]::GetDirectoryName($oldPath) -ne $PSScriptRoot -or [IO.Path]::GetFileName($oldPath) -notmatch '^Launcher([0-9]*)\.exe$') { throw 'Unexpected startup path' }
$oldVersion=[int]("0"+$Matches[1])
if ([int]($Release -replace '\D','') -lt $oldVersion) { throw 'Older release' }
$newValue='"'+$newFile.FullName+'"'
if ((Get-Item -LiteralPath $key).GetValue($name) -ne $value) { throw 'Startup entry changed' }
Set-ItemProperty -LiteralPath $key -Name $name -Value $newValue
if ((Get-Item -LiteralPath $key).GetValue($name) -cne $newValue) { throw 'Verification failed' }
$newValue
