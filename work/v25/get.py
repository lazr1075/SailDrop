import concurrent.futures,urllib.request,os,zipfile
g='https://dl.google.com/dl/android/maven2/com/android/tools/'
m='https://repo.maven.apache.org/maven2/'
u={'android.jar':m+'com/google/android/android/4.1.1.4/android-4.1.1.4.jar','aapt.jar':g+'build/aapt2/8.5.2-11315950/aapt2-8.5.2-11315950-windows.jar','r8.jar':g+'r8/8.5.35/r8-8.5.35.jar','apksig.jar':g+'build/apksig/8.5.2/apksig-8.5.2.jar','zxing.jar':m+'com/google/zxing/core/3.5.3/core-3.5.3.jar'}
u.update({'api.jar':m+'org/robolectric/android-all/8.1.0-robolectric-4611349/android-all-8.1.0-robolectric-4611349.jar','sqlite.jar':m+'org/xerial/sqlite-jdbc/3.49.1.0/sqlite-jdbc-3.49.1.0.jar'})
def get(k):
 try:
  if not os.path.exists(k): urllib.request.urlretrieve(u[k],k)
  with zipfile.ZipFile(k) as z:
   if k=='aapt.jar':z.extract('aapt2.exe')
   print(k,os.stat(k).st_size,z.testzip(),flush=True)
 except Exception as e:print(k,repr(e))
list(concurrent.futures.ThreadPoolExecutor(5).map(get,u))
