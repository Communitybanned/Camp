// Compile against System.IO.Compression and System.IO.Compression.FileSystem, run next to Camp.exe.
using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Collections;
using System.Windows.Forms;
using System.Drawing;
class ProfileTests {
 static Type camp=Assembly.LoadFrom(Path.GetFullPath("Camp.exe")).GetType("Camp");
 const BindingFlags Flags=BindingFlags.NonPublic|BindingFlags.Static;
 static object Call(string method,params object[] args){return camp.GetMethod(method,Flags).Invoke(null,args);}
 static void Assert(bool value,string label){if(!value)throw new Exception(label);}
 static void Zip(string file,params string[] pairs){
  using(var z=ZipFile.Open(file,ZipArchiveMode.Create))
   for(int i=0;i<pairs.Length;i+=2)using(var writer=new StreamWriter(z.CreateEntry(pairs[i]).Open()))writer.Write(pairs[i+1]);
 }
 static object ReadPack(string file,string target){return Call("LoadManifest",file,target,(Action<string>)Console.WriteLine);}
 static void Rejected(Action test){
  try{test();}catch(TargetInvocationException ex){if(ex.GetBaseException() is IOException)return;throw;}
  throw new Exception("Accepted invalid input");
 }
 static void Save(object platform,string dir){platform.GetType().GetMethod("Save").Invoke(platform,new object[]{dir});}
 [STAThread] static void Main(){
  var original=Environment.CurrentDirectory;
  var dir=Directory.CreateDirectory("profiles-"+Guid.NewGuid().ToString("N")).FullName;
  Environment.CurrentDirectory=dir;
  try{
   var all=(Array)Call("Runtimes");
   for(int i=0;i<all.Length;i++){
    var p=all.GetValue(i);
    string folder="Packs/Test"+i+"/client";Directory.CreateDirectory(folder+"/mods");
    File.WriteAllText("Packs/Test"+i+"/custom","1");Save(p,folder);
    Call("CopyPack",folder,"out"+i);
    Assert((string)Call("ProfileLabel","out"+i)==(string)p.GetType().GetProperty("Label").GetValue(p,null),"roundtrip");
   }
   Assert(!Call("ServerRoot","Test1").Equals(Call("ServerRoot","Test2")),"shared root");
   File.WriteAllText("out0/config/camp-runtime.txt","minecraft=1.21.1 forge=47.4.10 java=17");
   Rejected(()=>Call("RequiredForge","out0"));
   string index="{\"game\":\"minecraft\",\"formatVersion\":1,\"files\":[],\"dependencies\":{\"minecraft\":\"1.21.1\",\"fabric-loader\":\"0.20.1\"}}";
   Zip("pack.mrpack","modrinth.index.json",index,"overrides/config/a.txt","common","client-overrides/config/a.txt","client","server-overrides/config/a.txt","server","overrides/saves/world/level.dat","ignored");
   var fabric=ReadPack("pack.mrpack","mr");
   Save(fabric,"mr/client");
   Assert(File.ReadAllText("mr/client/config/a.txt")=="client"&&File.ReadAllText("mr/server-overrides/config/a.txt")=="server"&&!Directory.Exists("mr/client/saves"),"overrides");
   Zip("unsafe.mrpack","modrinth.index.json",index,"overrides/config/../../escape","x");
   Rejected(()=>ReadPack("unsafe.mrpack","bad"));
   Assert(!File.Exists("bad/escape"),"traversal");
   Assert(!(bool)Call("ModHost","https://cdn.modrinth.com.example.org/test.jar")&&!(bool)Call("ModHost","http://127.0.0.1/test.jar"),"hosts");
   Zip("curse.zip","manifest.json","{\"manifestType\":\"minecraftModpack\",\"minecraft\":{\"version\":\"1.21.1\",\"modLoaders\":[{\"id\":\"neoforge-21.1.269\",\"primary\":true}]},\"overrides\":\"overrides\",\"files\":[]}","overrides/config/b.txt","test");
   var neo=ReadPack("curse.zip","cf");Save(neo,"cf/client");
   Assert(((string)Call("ProfileLabel","cf/client")).Contains("NeoForge")&&File.Exists("cf/client/config/b.txt"),"curse");
   Zip("mr/client/mods/example.jar","fabric.mod.json","{\"id\":\"example\",\"environment\":\"client\",\"depends\":{\"minecraft\":\"1.21.1\",\"requiredmod\":\"*\"}}");
   var list=(IList)Call("InspectAll","mr/client",fabric,true);
   Assert((bool)list[0].GetType().GetField("ClientOnly").GetValue(list[0])&&((string)Call("CheckMods",list)).Contains("requiredmod"),"client mod and missing dependency");
   Zip("cf/client/mods/example.jar","META-INF/neoforge.mods.toml","[[mods]]\nmodId=\"demomod\"\n[[dependencies.demomod]]\nmodId=\"needsapi\"\ntype=\"required\"");
   Assert(((string)Call("CheckMods",Call("InspectAll","cf/client",neo,true))).Contains("needsapi"),"neo dependency");
   Zip("mr/client/mods/two.jar","fabric.mod.json","{\"id\":\"two\",\"version\":\"2.0.0\",\"breaks\":{\"example\":\"*\"},\"depends\":{\"missing\":\"*\"}}");
   Zip("mr/client/mods/three.jar","fabric.mod.json","{\"id\":\"three\",\"depends\":{\"two\":\">=3.0.0\"}}");
   File.Copy("mr/client/mods/example.jar","mr/client/mods/repeat.jar");
   var report=(IList)Call("Analyze",Call("InspectAll","mr/client",fabric,true),fabric,false);
   string issues=string.Join("|",report.Cast<object>().Select(x=>x.ToString()));
   Assert(issues.Contains("Повторяется example")&&issues.Contains("конфликтует с example")&&issues.Contains("требует two")&&issues.Contains("не найден missing"),"analysis: "+issues);
   Assert((bool)Call("Fits","2.1.0","[2.0,3.0)")&&!(bool)Call("Fits","3.0","[2.0,3.0)"),"ranges");
   Call("ToggleFiles","mr/client/mods",new[]{"example.jar","two.jar"},false);
   Assert(File.Exists("mr/client/mods/two.jar.disabled"),"off");
   Call("ToggleFiles","mr/client/mods",new[]{"example.jar.disabled","two.jar.disabled"},true);
   Directory.CreateDirectory("mr/client/saves/home");File.WriteAllText("mr/client/saves/home/level.dat","keep");
   var snapshot=(string)Call("Snapshot","mr");
   File.WriteAllText("mr/client/config/a.txt","changed");
   Call("RestoreSnapshot","mr",snapshot);
   Assert(File.ReadAllText("mr/client/config/a.txt")=="client"&&File.Exists("mr/client/saves/home/level.dat"),"restore settings");
   Call("DuplicateProfile","mr","duplicate");
   Assert(File.Exists("duplicate/client/mods/two.jar")&&!Directory.Exists("duplicate/client/saves"),"duplicate");
   Zip("map.zip","Map/level.dat","OK","Map/region/test","data");
   Call("ImportWorldZip","map.zip","mr/client/saves/Imported");
   Assert(File.ReadAllText("mr/client/saves/Imported/level.dat")=="OK","map");
   Zip("evil.zip","Map/level.dat","OK","Map/../escape","invalid");
   Rejected(()=>Call("ImportWorldZip","evil.zip","mr/client/saves/Bad"));
   Assert(!File.Exists("mr/client/saves/escape"),"zip slip");
   File.WriteAllLines("mr/client/options.txt",new[]{"lang:ru_ru","particles:2"});
   Call("GraphicsProfile","mr/client",3);
   Assert(File.ReadAllText("mr/client/options.txt").Contains("lang:ru_ru")&&File.ReadAllText("mr/client/options.txt.camp-before").Contains("particles:2"),"graphics backup");
   Console.WriteLine("OK analysis, conflicts, toggles, snapshots, duplicate, maps, graphics");
   Application.EnableVisualStyles();
   using(var form=(Form)Activator.CreateInstance(camp,true)){
    form.StartPosition=FormStartPosition.Manual;form.Location=new Point(-5000,-5000);form.Show();
    var flags=BindingFlags.Instance|BindingFlags.NonPublic;
    var packs=(ComboBox)camp.GetField("packs",flags).GetValue(form);
    packs.SelectedItem="Test4";
    camp.GetMethod("SelectHost",flags).Invoke(form,new object[]{"Test4"});
    foreach(int i in new[]{1,2,3,4,0}){
     camp.GetMethod("Navigate",flags).Invoke(form,new object[]{i});Application.DoEvents();
    }
    Assert(((Label)camp.GetField("heroVersion",flags).GetValue(form)).Text.Contains("NeoForge"),"UI profile");
   }
   Console.WriteLine("OK profiles, imports, server isolation, dependencies, UI");
  }finally{Environment.CurrentDirectory=original;Directory.Delete(dir,true);}
 }
}