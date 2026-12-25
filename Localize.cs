using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Web.Script.Serialization;

partial class Camp {
 static void WriteResource(string name,string path){
  Directory.CreateDirectory(Path.GetDirectoryName(path));
  using(var s=typeof(Camp).Assembly.GetManifestResourceStream(name))
  using(var output=File.Create(path))s.CopyTo(output);
 }
 static void Localize(string root){
  string k=Path.Combine(root,"kubejs");
  if(!Directory.Exists(Path.Combine(k,"data","riftborn")))return;
  WriteResource("CampRussian.json",Path.Combine(k,"assets","camp","lang","ru_ru.json"));
  Dictionary<string,string> labels;
  using(var r=new StreamReader(typeof(Camp).Assembly.GetManifestResourceStream("Dialogs.json")))
   labels=new JavaScriptSerializer().Deserialize<Dictionary<string,string>>(r.ReadToEnd());
  using(var hash=SHA256.Create()){
   foreach(string sub in new[]{"server_scripts","startup_scripts","data/riftborn"}){
    string folder=Path.Combine(k,sub);
    if(!Directory.Exists(folder))continue;
    bool js=sub!="data/riftborn";
    foreach(string file in Directory.GetFiles(folder,js?"*.js":"*.mcfunction",SearchOption.AllDirectories)){
     string original=File.ReadAllText(file);
     string translated=Regex.Replace(original,js?"'([^'\\r\\n]+)'":"\\x22text\\x22:\\x22([^\\x22]+)\\x22",m=>{
      string text=m.Groups[1].Value,value;
      string key=BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(text))).Replace("-","").ToLowerInvariant();
      if(!labels.TryGetValue(key,out value))return m.Value;
      return js?"'"+value+"'":"\"text\":\""+value+"\"";
     });
     if(original!=translated)File.WriteAllText(file,translated);
    }
   }
  }
 }
}
