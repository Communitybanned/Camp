using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Security.Cryptography;
using System.Collections.Generic;
using System.Text.RegularExpressions;

partial class Camp {
 static void TestChanges(string temp,System.Net.Sockets.TcpListener host,byte[] key){
  string src=temp+"/patch-source",root=temp+"/patch-dest";
  Directory.CreateDirectory(src+"/mods");
  File.WriteAllBytes(src+"/mods/big.jar",new byte[1200000]);
  File.WriteAllText(src+"/mods/tiny.jar","abc");
  foreach(int step in new[]{0,1,2,3}){
   if(step==2)File.WriteAllText(src+"/mods/tiny.jar","xyz");
   if(step==3)File.Delete(src+"/mods/tiny.jar");
   string zip=temp+"/patch"+step+".zip";
   ZipFile.CreateFromDirectory(src,zip);
   var index=IndexPack(zip);
   var send=System.Threading.Tasks.Task.Run(()=>Serve(host.AcceptTcpClient(),zip,key,src,null,index));
   string report="";
   Receive(System.Net.IPAddress.Loopback,((System.Net.IPEndPoint)host.LocalEndpoint).Port,key,root,(i,msg)=>report=msg);
   send.Wait();
   if(!report.Contains("файлов: "+(step==0?2:step==2?1:0)))throw new Exception(report);
   if(step==2&&File.ReadAllText(root+"/client/mods/tiny.jar")!="xyz")throw new Exception("changed");
   if(step==3&&File.Exists(root+"/client/mods/tiny.jar"))throw new Exception("removed");
  }
 }
 static readonly byte[] Delta=Encoding.ASCII.GetBytes("Camp06D:");
 const long MaxPack=6L*1024*1024*1024;
 class EntryInfo {
  public string name,hash;
  public long size;
 }
 static string SafePart(string name){
  var p=name.Replace('\\','/').Split('/');
  if(p.Length<2||!parts.Contains(p[0])||p.Any(v=>v.Length==0||v.Trim()!=v||v.EndsWith(".")||
     v.IndexOfAny(Path.GetInvalidFileNameChars())>=0||Regex.IsMatch(v,@"^(CON|PRN|AUX|NUL|COM\d|LPT\d)(\.|$)",RegexOptions.IgnoreCase)))
      throw new IOException("Недопустимый путь в сборке.");
  return Path.Combine(p);
 }
 static byte[] IndexPack(string zip){
  using(var ms=new MemoryStream())using(var w=new BinaryWriter(ms))using(var z=ZipFile.OpenRead(zip))
  using(var sha=SHA256.Create()){
   var files=z.Entries.Where(e=>e.Name.Length!=0).ToArray();
   if(files.Length>100000)throw new IOException("Слишком много файлов.");
   w.Write(files.Length);long total=0;
   foreach(var e in files){
    if((total=checked(total+e.Length))>MaxPack)throw new IOException("Сборка больше 6 ГБ.");
    w.Write(SafePart(e.FullName));w.Write(e.Length);
    using(var input=e.Open())w.Write(sha.ComputeHash(input));
   }
   return ms.ToArray();
  }
 }
 static void SendChanges(Stream s,string zip,byte[] key,byte[] challenge,byte[] index){
  var w=new BinaryWriter(s);
  w.Write(index.Length);w.Write(Sign(key,challenge.Concat(index).ToArray()));w.Write(index);
  using(var z=ZipFile.OpenRead(zip)){
   var files=z.Entries.Where(e=>e.Name.Length!=0).ToArray();
   var request=new BinaryReader(s).ReadBytes(files.Length);
   if(request.Length!=files.Length)throw new EndOfStreamException();
   for(int i=0;i<files.Length;i++)if(request[i]==1)using(var input=files[i].Open())input.CopyTo(s);
  }
 }
 static void ReceiveChanges(Stream s,string root,string work,byte[] key,byte[] challenge,Action<int,string> report,DownloadClock meter){
  var reader=new BinaryReader(s);
  int length=reader.ReadInt32();
  if(length<4||length>32*1024*1024)throw new IOException("Ошибка размера списка файлов.");
  byte[] tag=Read32(s),index=reader.ReadBytes(length);
  if(index.Length!=length)throw new EndOfStreamException();
  Check(tag,Sign(key,challenge.Concat(index).ToArray()));
  string stage=work+"/stage";Directory.CreateDirectory(stage+"/mods");
  var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  var list=new List<EntryInfo>();long total=0,needed=0;
  using(var r=new BinaryReader(new MemoryStream(index))){
   int n=r.ReadInt32();
   if(n<0||n>100000)throw new IOException("Ошибка числа файлов.");
   for(int i=0;i<n;i++){
    var item=new EntryInfo{name=SafePart(r.ReadString()),size=r.ReadInt64(),hash=BitConverter.ToString(Read32(r.BaseStream)).Replace("-","")};
    if(!names.Add(item.name)||item.size<0||(total=checked(total+item.size))>MaxPack)throw new IOException("Ошибка списка файлов.");
    list.Add(item);
   }
   if(r.BaseStream.Position!=length)throw new InvalidDataException();
  }
  var ask=new byte[list.Count];var clock=System.Diagnostics.Stopwatch.StartNew();
  for(int i=0;i<list.Count;i++){
   var e=list[i];string local=Path.Combine(root+"/client",e.name),dst=Path.Combine(stage,e.name);
   Directory.CreateDirectory(Path.GetDirectoryName(dst));
   if(!File.Exists(local)||new FileInfo(local).Length!=e.size||!Matches(local,e.hash)){ask[i]=1;needed+=e.size;}
   if(i==0||clock.ElapsedMilliseconds>150){report(i*100/list.Count,"Сверка файлов   "+(i+1)+" / "+list.Count);clock.Restart();}
  }
  s.Write(ask,0,ask.Length);
  if(needed>0)meter.Start(needed);
  long done=0;var buffer=new byte[81920];clock.Restart();long stamp=-250;
  for(int i=0;i<list.Count;i++)if(ask[i]!=0){
   var e=list[i];var dst=Path.Combine(stage,e.name);
   using(var output=File.Open(dst,FileMode.CreateNew,FileAccess.Write)){
    long left=e.size;
    while(left>0){
     int read=s.Read(buffer,0,(int)Math.Min(left,buffer.Length));
     if(read==0)throw new EndOfStreamException("Загрузка прервалась.");
     output.Write(buffer,0,read);left-=read;done+=read;meter.Add(read);
     if(clock.ElapsedMilliseconds-stamp>=200){
      stamp=clock.ElapsedMilliseconds;
      report((int)(done*100/needed),string.Format("Изменения   {0:F1} / {1:F1} МБ    •    {2:F1} МБ/с",done/1048576d,needed/1048576d,done/1048576d/Math.Max(.1,clock.Elapsed.TotalSeconds)));
     }
    }
   }
   if(!Matches(dst,e.hash))throw new IOException("Ошибка проверки "+e.name);
  }
  meter.Stop();
  int changes=ask.Count(x=>x==1);
  bool removed=parts.Any(p=>Directory.Exists(root+"/client/"+p)&&Directory.EnumerateFiles(root+"/client/"+p,"*",SearchOption.AllDirectories)
    .Any(f=>!names.Contains(f.Substring((root+"/client/").Length).Replace('/','\\'))));
  if(changes!=0||removed||!Directory.Exists(root+"/client/mods")){
   report(100,"Подготовка проверенной копии…");
   for(int i=0;i<list.Count;i++)if(ask[i]==0){
    var e=list[i];string dst=Path.Combine(stage,e.name);
    File.Copy(Path.Combine(root+"/client",e.name),dst);
    if(!Matches(dst,e.hash))throw new IOException("Файл изменился во время проверки: "+e.name);
   }
   Swap(root,stage);
  }
  report(100,string.Format("Сборка актуальна. Получено файлов: {0}   •   {1:F1} МБ из {2:F1} МБ",changes,done/1048576d,total/1048576d));
 }
}
