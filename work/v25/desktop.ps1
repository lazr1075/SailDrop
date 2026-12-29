$ErrorActionPreference="Stop"
Set-Location $PSScriptRoot
$csc='C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
& $csc /nologo /target:winexe /platform:anycpu /optimize+ /codepage:65001 /win32icon:app.ico /out:../../outputs/SailDrop-V2.5/SailDrop-V2.5.exe /r:System.Security.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:qrlib/lib/net40/QRCoder.dll /resource:qrlib/lib/net40/QRCoder.dll,qr /resource:guide.html,guide /resource:../../outputs/SailDrop-V2.5/SailDrop-V2.5.apk,phone.apk /resource:QRCoder-LICENSE.txt,license Receiver.cs App.cs Library.cs Shell.cs Records.cs Batch.cs Inbox.cs
if($LASTEXITCODE -ne 0){throw "Build failed"}
