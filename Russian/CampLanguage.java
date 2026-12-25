import java.io.*;
import java.util.*;
import java.lang.instrument.*;
import java.security.ProtectionDomain;
import java.nio.charset.StandardCharsets;
public final class CampLanguage implements ClassFileTransformer {
 private final Map<String,String> labels=new HashMap<>();
 public static void premain(String args,Instrumentation agent) throws IOException {
  var lang=new CampLanguage();
  try(var r=new BufferedReader(new InputStreamReader(CampLanguage.class.getResourceAsStream("/labels.tsv"),StandardCharsets.UTF_8))){
   r.lines().forEach(l->{String[] a=l.split("\t",2);lang.labels.put(a[0],a[1]);});
  }
  agent.addTransformer(lang);
 }
 // Only replace literal captions in Essential settings. Leave the mod archive untouched.
 public byte[] transform(ClassLoader loader,String name,Class<?> redefined,ProtectionDomain domain,byte[] data){
  if(name==null || !(name.startsWith("gg/essential/config/EssentialConfig")||name.startsWith("gg/essential/gui/vigilancev2/")||name.startsWith("gg/essential/vigilance/gui/")))return null;
  try{
   var in=new DataInputStream(new ByteArrayInputStream(data));
   var bytes=new ByteArrayOutputStream(data.length);
   var out=new DataOutputStream(bytes);
   out.writeLong(in.readLong());int count=in.readUnsignedShort();out.writeShort(count);
   var constants=new byte[count][];var stringIds=new HashSet<Integer>();
   for(int i=1;i<count;i++){
    int pos=data.length-in.available(),idx=i;
    switch(in.readUnsignedByte()){
     case 1 -> in.skipNBytes(in.readUnsignedShort());
     case 8 -> stringIds.add(in.readUnsignedShort());
     case 5,6 -> {i++;in.skipNBytes(8);}
     case 7,16,19,20 -> in.skipNBytes(2);
     case 15 -> in.skipNBytes(3);
     case 3,4,9,10,11,12,17,18 -> in.skipNBytes(4);
     default -> {return null;}
    }
    constants[idx]=Arrays.copyOfRange(data,pos,data.length-in.available());
   }
   int changed=0;
   for(int i=1;i<count;i++){
    byte[] v=constants[i];if(v==null)continue;
    if(v[0]==1&&stringIds.contains(i)){
     String key=new DataInputStream(new ByteArrayInputStream(v,1,v.length-1)).readUTF();
     String value=labels.get(key);
     if(value!=null){out.writeByte(1);out.writeUTF(value);changed++;continue;}
    }
    out.write(v);
   }
   if(changed==0)return null;
   in.transferTo(out);return bytes.toByteArray();
  }catch(IOException e){return null;}
 }
}
