# SailDrop 2.5 — source and test notes

Build on Windows 10/11 with .NET Framework 4.8, PowerShell 7, Python 3 and JDK 21. Extract with the work/v25 and outputs/SailDrop-V2.5 directory layout intact. Run commands from work/v25.

1. Run python get.py for Android resources, build tools and test dependencies. The API 27 Android jar is compile-only. Use the NuGet package QRCoder 1.7.0, unzipped to qrlib so that qrlib/lib/net40/QRCoder.dll exists. Its license is included.
2. Run android.ps1 to compile the Android app. Signer.java signs and verifies it with apksig. The first local build generates new signing credentials. To sign with your own previous credentials, set SD_SIGN_DIR to their directory before building. Keep local.p12 and private-local.txt private. An APK signed by another key cannot update a previous installation in place. Do not uninstall the old app without saving its contents.
3. Run desktop.ps1 to compile Batch.cs, App.cs, Inbox.cs, Records.cs, Shell.cs, Library.cs and Receiver.cs. The executable embeds the APK, pairing page and QR renderer. No server-side deployment is required. Port 43828 uses TCP for transfer and UDP for discovery. The Android package is local.saildrop.two.
4. Optional tests use python test.py. Supply a small sample JPEG at work/photo.jpg. This compiles a loopback test receiver and a JVM client from the actual Wire and Book sources with a JDBC adapter in place of Android system calls. Test state is stored in a unique run folder. Tests require a Windows user profile with DPAPI. They do not register devices on your private network. Look.cs renders an offscreen demo, using fictitious messages and a sample image.

Production sources are App.cs, Inbox.cs, Records.cs, Shell.cs, Library.cs, Receiver.cs, Send.java, Feed.java, Book.java, Wire.java, Discovery.java, Lan.java, Job.java, AndroidManifest.xml and guide.html. The build scripts never compile the test receiver, JDBC adapter or Java test client into the release. No production keys, user data, third-party services or Tailscale login are included in this archive.

The loopback suite uses TestLan.java in place of Android networking and a temporary copy of Wire.java allowing only two additional loopback addresses. The test client exercises signed discovery on loopback with unicast targets instead of Wi-Fi broadcast. Use two real networks to verify Android and router behavior.

Version 2.2 uses logo.ps1 in the Android build to generate both icons. Run the Android build first. Run look.ps1 for offscreen rendering and assertions. check-shell.ps1 briefly opens an isolated preview window with one synthetic unread message, verifies the taskbar API, minimizes, clears the badge and exits. No real messages are accessed. test.py also runs FeedCheck.java, covering the Android list queries and refresh behavior with SQLite. These test adapters do not emulate Android rendering.

Run compat.ps1 on Windows to check scaling and redraws without changing OS display settings. Repro.cs is a separate diagnostic harness, excluded from the production build. It tests a local TCP bind without listening and checks background painting.

Version 2.3 adds record management and list image previews. Run look.ps1 and compat.ps1 for populated offscreen layouts. The temporary ShellCheck window tests asynchronous image decoding and native right clicks on its own list. test.py uses only an isolated database and temporary file copies for its deletion tests.

Version 2.4 adds click.ps1 for native selection and pixel checks in an isolated Windows test window, and review.ps1 for pagination, filtering, drafts and pinning. Run these from an interactive desktop. test.py uses temporary copies of Receiver.cs and Wire.java on loopback port 43829 so the user's running release can keep port 43828.

Version 2.5 builds both platforms. Run batch-test.ps1 to open a disposable test library with a sample JPEG at work/photo.jpg. It tests selection, batch actions and the confirmation dialog. The loopback suite also transfers 100 sample photo copies as one share. Only test files in the disposable library are purged. The APK verification compares with outputs/SailDrop-V2.2/SailDrop-V2.2.apk when available.
