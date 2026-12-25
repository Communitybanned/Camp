using System;
using System.IO;
using System.Net;

partial class Camp {
 const string PacketJar="packetfixer-3.3.2-1.18-1.20.4-merged.jar";
 const string PacketHash="12F96ECB8E61E0B3D3F0CA5701F479904904501DD251AA7BB60205AFDF6BC2CE";
 static void PatchRift(string root){
  if(!Directory.Exists(Path.Combine(root,"kubejs/data/riftborn")))return;
  string mods=Path.Combine(root,"mods");
  string dest=Path.Combine(mods,PacketJar);
  Directory.CreateDirectory(mods);
  if(!Matches(dest,PacketHash)){
   foreach(string file in Directory.GetFiles(mods,"*packetfixer*.jar")){
    if(Matches(file,PacketHash)){dest=file;break;}
    throw new IOException("В папке mods уже есть другой Packet Fixer. Перемести его из папки и повтори запуск: "+file);
   }
   if(!File.Exists(dest)){
    ServicePointManager.SecurityProtocol|=SecurityProtocolType.Tls12;
    string source=Fetch("https://cdn.modrinth.com/data/c7m1mi73/versions/9F4NGhGR/"+PacketJar,".camp/downloads/"+PacketJar,PacketHash);
    AddMissing(source,dest);
   }
   if(!Matches(dest,PacketHash))throw new IOException("Не удалось проверить Packet Fixer.");
  }
  EnsureSkinLink(root);
  string script=Path.Combine(root,"kubejs/server_scripts/01_first_awaken.js");
  if(!File.Exists(script))return;
  string original=File.ReadAllText(script);
  string fixedScript=original.Replace("p.give('minecraft:bread', 6)","p.give(Item.of('minecraft:bread', 6))")
                             .Replace("p.give('minecraft:torch', 16)","p.give(Item.of('minecraft:torch', 16))");
  if(original!=fixedScript)File.WriteAllText(script,fixedScript);
 }
}
