$ErrorActionPreference = 'Stop'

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
