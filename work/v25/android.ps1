$ErrorActionPreference="Stop"
Set-Location $PSScriptRoot
function Assert-Success { if($LASTEXITCODE -ne 0){throw "Build step failed, exit code $LASTEXITCODE"} }
New-Item -ItemType Directory -Force -Path res/drawable,classes,dex | Out-Null
& "$PSScriptRoot/logo.ps1"
.\aapt2.exe compile --dir res -o res.zip
Assert-Success
.\aapt2.exe link -o app.zip -I android.jar --manifest AndroidManifest.xml res.zip
Assert-Success
javac -encoding UTF-8 --release 8 -classpath api.jar -d classes Discovery.java Feed.java Lan.java Wire.java Send.java Book.java Job.java
Assert-Success
jar cf src.jar -C classes local
java -classpath r8.jar com.android.tools.r8.D8 --lib api.jar --min-api 26 --output dex src.jar
Assert-Success
python -c "import zipfile; z=zipfile.ZipFile('app.zip','a'); z.write('dex/classes.dex','classes.dex',8);z.close()"
Assert-Success
$signDir=if($env:SD_SIGN_DIR){$env:SD_SIGN_DIR}else{$PSScriptRoot}
if($env:SD_SIGN_DIR -and !(Test-Path (Join-Path $signDir 'local.p12'))){throw "Missing signing credentials"}
if(!(Test-Path (Join-Path $signDir 'local.p12'))){
 $env:SD_PASS=[Guid]::NewGuid().ToString('N')
 $env:SD_PASS | Set-Content -Encoding ascii 'private-local.txt'
 keytool -genkeypair -alias local -keystore local.p12 -storetype PKCS12 -storepass:env SD_PASS -keyalg RSA -keysize 3072 -dname "CN=SailDrop Local" -validity 10000
 Assert-Success
}
$env:SD_PASS=(Get-Content (Join-Path $signDir 'private-local.txt') -Raw).Trim()
javac -cp apksig.jar Signer.java
Assert-Success
java -cp "apksig.jar;." Signer $signDir
$env:SD_PASS=$null
Assert-Success
.\aapt2.exe dump badging ../../outputs/SailDrop-V2.5/SailDrop-V2.5.apk | Select-Object -First 9
