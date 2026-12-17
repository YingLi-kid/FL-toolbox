param([string]$Sdk='X:\Sdk')
$ErrorActionPreference='Stop'
Push-Location $PSScriptRoot
try {
 $jar=Join-Path $Sdk 'platforms\android-37.0\android.jar'
 $d8=Join-Path $Sdk 'build-tools\36.0.0\d8.bat'
 New-Item -ItemType Directory -Force obj\phone,resources\phone | Out-Null
 javac --release 11 -cp $jar -d obj\phone PhoneApps.java
 if($LASTEXITCODE){throw 'javac failed'}
 & $d8 --min-api 26 --lib $jar --output resources\phone\apps.jar obj\phone\PhoneApps.class
 if($LASTEXITCODE){throw 'D8 failed'}
} finally {Pop-Location}
