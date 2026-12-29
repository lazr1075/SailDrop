import com.android.apksig.*;
import java.io.*;
import java.security.*;
import java.security.cert.X509Certificate;
import java.util.*;
class Signer {
 public static void main(String[] args)throws Exception{
  char[] pw=System.getenv("SD_PASS").toCharArray();
  KeyStore k=KeyStore.getInstance("PKCS12");
  try(FileInputStream in=new FileInputStream(new File(args[0],"local.p12"))){k.load(in,pw);}
  ApkSigner.SignerConfig config=new ApkSigner.SignerConfig.Builder("SailDrop",(PrivateKey)k.getKey("local",pw),Collections.singletonList((X509Certificate)k.getCertificate("local"))).build();
  File apk=new File("../../outputs/SailDrop-V2.5/SailDrop-V2.5.apk");
  new ApkSigner.Builder(Collections.singletonList(config)).setInputApk(new File("app.zip")).setOutputApk(apk).setMinSdkVersion(26).setV1SigningEnabled(false).setV2SigningEnabled(true).setV3SigningEnabled(true).setV4SigningEnabled(false).build().sign();
  ApkVerifier.Result result=new ApkVerifier.Builder(apk).build().verify();
  System.out.println("Verified "+result.isVerified()+" v2="+result.isVerifiedUsingV2Scheme()+" v3="+result.isVerifiedUsingV3Scheme()+" "+result.getAllErrors());
  if(!result.isVerified())System.exit(1);
  File old=new File("../../outputs/SailDrop-V2.2/SailDrop-V2.2.apk");
  if(old.isFile()){
   ApkVerifier.Result previous=new ApkVerifier.Builder(old).build().verify();
   if(!previous.isVerified()||!result.getSignerCertificates().equals(previous.getSignerCertificates()))throw new Exception("APK signer changed");
   System.out.println("Verified same signer as V2.2");
  }
 }
}
