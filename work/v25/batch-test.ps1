$ErrorActionPreference="Stop"
Set-Location $PSScriptRoot
& C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe /nologo /codepage:65001 /target:exe /main:BatchCheck /win32icon:app.ico /out:batch-test.exe /r:System.Security.dll /r:qrlib/lib/net40/QRCoder.dll App.cs Library.cs Receiver.cs Inbox.cs Shell.cs Records.cs Batch.cs BatchCheck.cs
if($LASTEXITCODE -ne 0){throw "compile failed"}
./batch-test.exe

if($LASTEXITCODE -ne 0){throw "BatchCheck test failed"}
