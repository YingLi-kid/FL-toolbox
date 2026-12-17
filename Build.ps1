$ErrorActionPreference="Stop"
Push-Location $PSScriptRoot
try {
 $folder=Join-Path $PSScriptRoot 'release'
 dotnet publish -c Release --no-restore -o $folder
 if($LASTEXITCODE -ne 0){throw 'publish failed'}
 $base=Join-Path $folder 'resources'
 $lines=Get-ChildItem -LiteralPath $base -Recurse -File | Where-Object Name -ne 'sha256.txt' | Sort-Object FullName | ForEach-Object {
  $rel=$_.FullName.Substring($base.Length+1)
  $hash=(Get-FileHash -LiteralPath (Join-Path "$PSScriptRoot\resources" $rel)).Hash
  if((Get-FileHash -LiteralPath $_.FullName).Hash -ne $hash){throw $rel}
  $hash+'  '+$rel
 }
 $lines|Set-Content -Encoding ascii resources\sha256.txt
 Copy-Item resources\sha256.txt $base -Force
} finally { Pop-Location }
