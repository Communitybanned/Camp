using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;

partial class Camp {
 static void EnsureSkinLink(string root){
  string dest=Path.Combine(root,"mods/CampSkins.jar");
  using(var source=typeof(Camp).Assembly.GetManifestResourceStream("CampSkins.jar"))
  using(var hash=SHA256.Create()){
   var expected=BitConverter.ToString(hash.ComputeHash(source)).Replace("-","");
   if(Matches(dest,expected))return;
   if(File.Exists(dest))throw new IOException("В mods уже есть другой CampSkins.jar. Закрой игру и перенеси его в другую папку.");
   Directory.CreateDirectory(Path.GetDirectoryName(dest));
   string temp=dest+"."+Guid.NewGuid().ToString("N")+".tmp";
   try{
    WriteResource("CampSkins.jar",temp);
    if(!Matches(temp,expected))throw new IOException("Не удалось проверить Camp Skins.");
    File.Move(temp,dest);
   }finally{if(File.Exists(temp))File.Delete(temp);}
  }
 }
 static void PrepareSkin(string root,string nick){
  if(!File.Exists(Path.Combine(root,"mods/CampSkins.jar")))return;
  string dest=Path.Combine(root,".camp-skin");
  var pref=Path.Combine(root,"camp-character.txt");
  if(File.Exists(pref)&&File.ReadLines(pref).FirstOrDefault()==nick && !File.Exists(Path.Combine(root,".camp-skin-private"))){
   foreach(var variant in new[]{"default","slim"}){
    string file=Path.Combine(root,skinRoot+variant+"/"+nick+".png");
    if(!File.Exists(file))continue;
    using(var image=OpenSkin(file)){
     File.WriteAllBytes(dest,Frame(nick,variant=="slim",image).Skip(16).ToArray());
     return;
    }
   }
  }
  if(File.Exists(dest))File.Delete(dest);
 }
}
