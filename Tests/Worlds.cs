using System;
using System.IO;
using System.Windows.Forms;
using System.Reflection;
class Test {
 static Type t=Assembly.LoadFrom(Path.GetFullPath("Camp.exe")).GetType("Camp");
 static void Apply(string root,string name){t.GetMethod("ApplyServerWorld",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{root,name});}
 static void Assert(bool ok,string msg){if(!ok)throw new Exception(msg);}
 [STAThread] static void Main(){
 var dir=Directory.CreateDirectory("test-"+Guid.NewGuid().ToString("N"));Directory.SetCurrentDirectory(dir.FullName);
 foreach(var name in new[]{"Alpha","Beta","Guest"}){
  string p="Packs/"+name,root=p+"/server";
  Directory.CreateDirectory(p+"/client/mods");File.WriteAllText(p+"/custom","");
  if(name=="Guest")continue;
  Directory.CreateDirectory(root+"/"+name);
  File.WriteAllText(root+"/"+name+"/level.dat","original");File.WriteAllText(root+"/server.properties","level-name="+name+"\r\nlevel-seed=42\r\nmotd=x\r\n");
  File.WriteAllText(root+"/start-server.cmd","");File.WriteAllText(root+"/eula.txt","eula=true");
 }
 var b=Path.GetFullPath("Packs/Beta/server");
 Directory.CreateDirectory(b+"/Second");File.WriteAllText(b+"/Second/level.dat","data");
 Directory.CreateDirectory(b+"/New");File.WriteAllText(b+"/New/.camp-seed","123");
 var stat=BindingFlags.Static|BindingFlags.NonPublic;
 var manage=t.GetMethod("ManageWorld",stat);
 var due=t.GetMethod("BackupDue",stat);
 manage.Invoke(null,new object[]{b,2,"","","Beta",""});
 Assert(!(bool)due.Invoke(null,new object[]{b,"Beta",6}),"recent backup");
 Assert((bool)due.Invoke(null,new object[]{b,"Second",6}),"separate backup");
 var backup=Path.GetFileName(Directory.GetDirectories(b+"/CampBackups")[0]);
 manage.Invoke(null,new object[]{b,3,"Recovered","","",backup});
 Assert(File.ReadAllText(b+"/Recovered/level.dat")=="original"&&File.Exists(b+"/Beta/level.dat"),"restore");
 Apply(b,"Beta");
 File.WriteAllText("bad-index.json","broken");
 Assert(!(bool)t.GetMethod("ReadableIndex",stat).Invoke(null,new object[]{"bad-index.json"}),"bad index");
 var flags=BindingFlags.Instance|BindingFlags.NonPublic;
 using(var form=(Form)Activator.CreateInstance(t,true)){
 form.StartPosition=FormStartPosition.Manual;form.Left=-5000;form.Show();
 Func<string,ComboBox> get=k=>(ComboBox)t.GetField(k,flags).GetValue(form);
 Action<int> nav=i=>{t.GetMethod("Navigate",flags).Invoke(form,new object[]{i});Application.DoEvents();};
 var lobby=get("packs");lobby.SelectedItem="Alpha";nav(3);
 var pack=get("hostPack");var world=get("hostWorld");
 pack.SelectedItem="Beta";
 Assert(lobby.Text=="Alpha"&&world.Items.Count==4&&world.Items.Contains("Recovered")&&world.Text=="Beta"&&!world.Items.Contains("Alpha"),"profiles");
 world.SelectedItem="Second";nav(0);nav(3);
 Assert(world.Text=="Second"&&File.ReadAllText(b+"/server.properties").Contains("level-name=Beta"),"selection");
 using(File.Open(b+"/Second/session.lock",FileMode.Create,FileAccess.ReadWrite,FileShare.None)){
 try{Apply(b,"Second");throw new Exception("lock not checked");}catch(TargetInvocationException ex){if(!(ex.InnerException is IOException))throw;}
 }
 Apply(b,world.Text);
 Assert(File.ReadAllText(b+"/server.properties").Contains("level-name=Second")&&File.ReadAllText(b+"/Second/level.dat")=="data","switch");
 Apply(b,"New");Assert(File.ReadAllText(b+"/server.properties").Contains("level-seed=123"),"seed");
 Assert(File.ReadAllText("Packs/Alpha/server/server.properties").Contains("level-name=Alpha"),"other");
 pack.SelectedItem="Guest";Assert(!world.Enabled&&!((Button)t.GetField("launchServer",flags).GetValue(form)).Visible,"guest");
 pack.SelectedItem="Beta";Assert(world.Text=="New"&&world.Enabled,"back");
 t.GetField("backingUp",flags).SetValue(form,true);nav(3);Assert(!world.Enabled&&!pack.Enabled,"backup");
 t.GetField("backingUp",flags).SetValue(form,false);
 lobby.SelectedItem="Beta";
 t.GetField("backingUp",flags).SetValue(form,false);
 form.Close();
 Assert(File.ReadAllText(".camp/last-profile.txt")=="Beta","save last profile");
 foreach(var expected in new[]{"Beta","Alpha"}){
  if(expected=="Alpha")Directory.Move("Packs/Beta","RemovedBeta");
  using(var reopened=(Form)Activator.CreateInstance(t,true)){
   Assert(((ComboBox)t.GetField("packs",flags).GetValue(reopened)).Text==expected,"reopen or fallback");
  }
 }
 Console.WriteLine("OK selection, world lock, backup, restore, last profile and fallback");
 }
 }
}
