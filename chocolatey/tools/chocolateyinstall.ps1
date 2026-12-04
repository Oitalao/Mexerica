$ErrorActionPreference = 'Stop'

# Mexerica needs Windows 10 version 2004 (build 19041) or newer; its installer refuses older systems.
$build = [int](Get-CimInstance -ClassName Win32_OperatingSystem).BuildNumber
if ($build -lt 19041) {
  throw "Mexerica requires Windows 10 version 2004 (build 19041) or newer, or Windows 11. This system is build $build."
}

$packageArgs = @{
  packageName    = $env:ChocolateyPackageName
  fileType       = 'exe'
  url64bit       = 'https://github.com/Oitalao/Mexerica/releases/download/v1.5.0/Mexerica-1.5.0-instalador.exe'
  checksum64     = '34C9777465AC787E259D99C613EAF7B69B94F26DEE44F2CC3496EDF275466781'
  checksumType64 = 'sha256'
  silentArgs     = '/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /SP-'
  validExitCodes = @(0)
  softwareName   = 'Mexerica*'
}

Install-ChocolateyPackage @packageArgs
