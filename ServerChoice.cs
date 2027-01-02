using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;

partial class Camp {
 ComboBox hostPack,hostWorld;
 bool fillingHost;
 string pinnedHost,worldSource;
 string HostPack {get{return hostPack.SelectedItem as string??packs.Text;}}
 string HostRoot {get{return ServerRoot(HostPack);}}
 static bool IsCustom(string name){return File.Exists("Packs/"+name+"/custom")||File.Exists("Packs/"+name+"/origin");}
 static string ServerRoot(string name){
  string own="Packs/"+name+"/server";
  return Path.GetFullPath(IsCustom(name)||name=="CampFriends"||File.Exists(own+"/start-server.cmd")?own:name==Rift?"Server/Riftborn":"Server");
 }
 static bool RemoteProfile(string name){
  return (name=="CampFriends"||IsCustom(name))&&!File.Exists(ServerRoot(name)+"/start-server.cmd");
 }
 static bool CanHost(string name){
  return !RemoteProfile(name)&&File.Exists(ServerRoot(name)+"/start-server.cmd");
 }
 void BuildServerChoices(Panel host){
  Txt(host,"Сборка сервера",2,47,371,25,10,muted,true);
  worldCaption=Txt(host,"Мир для запуска",397,47,370,25,10,muted,true);
  hostPack=Put(host,new CampSelect{DropDownStyle=ComboBoxStyle.DropDownList,FlatStyle=FlatStyle.Flat,BackColor=tile,ForeColor=Color.White,AccessibleName="Сборка сервера"},2,76,377,33);
  hostWorld=Put(host,new CampSelect{DropDownStyle=ComboBoxStyle.DropDownList,FlatStyle=FlatStyle.Flat,BackColor=tile,ForeColor=Color.White,AccessibleName="Мир для запуска"},397,76,375,33);
  hostPack.SelectedIndexChanged+=delegate{
   if(fillingHost||hostPack.SelectedIndex<0||managed!=null||backingUp)return;
   SelectHost(HostPack);
  };
  hostWorld.SelectedIndexChanged+=delegate{
   if(!fillingHost&&hostWorld.SelectedIndex>=0&&!FriendMode)status.Text="При запуске: "+HostPack+"   /   "+hostWorld.Text;
  };
 }
 void SelectHost(string name){
  if(managed!=null||backingUp||!packs.Items.Contains(name))return;
  pinnedHost=name;
  if(worldSource!=HostRoot)console.Clear();
  RefreshHome();
  status.Text=FriendMode?"Сервер друга   /   "+name:CanHost(name)?"Сервер: "+name+"   /   Мир: "+hostWorld.Text:"У этой сборки нет локального сервера.";
 }
 void RefreshServerChoices(){
  if(hostPack==null||fillingHost)return;
  fillingHost=true;
  try{
   if(pinnedHost!=null&&!packs.Items.Contains(pinnedHost))pinnedHost=null;
   string choice=managed!=null||backingUp?HostPack:pinnedHost??packs.Text;
   if(!hostPack.Items.Cast<string>().SequenceEqual(packs.Items.Cast<string>())){
    hostPack.Items.Clear();
    hostPack.Items.AddRange(packs.Items.Cast<object>().ToArray());
   }
   hostPack.SelectedItem=choice;
   string root=HostRoot;
   bool local=CanHost(choice);
   string eula=Path.Combine(root,"eula.txt");
   acceptFor=local&&!Accepted(eula)?eula:null;
   launchServer.Text=acceptFor==null?"Запустить сервер":"Принимаю EULA и запускаю";
   eulaStatus.Text=acceptFor!=null?"Прочитай соглашение Minecraft. Если согласен, нажми «Принимаю EULA и запускаю».":"Новый мир можно создать в «Управлении мирами». Выбор мира применяется при запуске. Резервные копии хранятся в CampBackups.";
   string prior=worldSource==root?hostWorld.SelectedItem as string:null;
   hostWorld.Items.Clear();worldSource=null;
   if(!local){hostWorld.Items.Add(Tr("Новый мир после установки"));hostWorld.SelectedIndex=0;return;}
   string currentName=WorldName(root);
   var all=WorldFolders(root,true);
   hostWorld.Items.AddRange(all);
   if(!hostWorld.Items.Contains(currentName))hostWorld.Items.Insert(0,currentName);
   hostWorld.SelectedItem=prior!=null&&hostWorld.Items.Contains(prior)?prior:currentName;
   if(all.Length==0&&acceptFor==null)
    eulaStatus.Text="При первом запуске сервер создаст выбранный мир. Другой мир можно создать в «Управлении мирами».";
   worldSource=root;
  }catch(Exception e){
   hostWorld.Items.Clear();worldSource=null;
   status.Text="Не удалось загрузить список миров: "+e.Message;
  }finally{fillingHost=false;}
 }
 static void ApplyServerWorld(string root,string name){
  var dir=WorldPath(root,name);
  if(name==WorldName(root)){
   using(WorldGuard(root)){}
   return;
  }
  if(!WorldFolders(root,true).Contains(name))throw new IOException("Мир недоступен. Проверь список миров.");
  string targetLock=Path.Combine(dir,"session.lock");
  if(File.Exists(targetLock))CheckPlain(targetLock);
  using(File.Exists(targetLock)?File.Open(targetLock,FileMode.Open,FileAccess.ReadWrite,FileShare.None):null)
   ManageWorld(root,1,"","",name,"");
 }
 void CopyHostAddress(){
  if(managed!=null){CopyAddress(bind,false);return;}
  if(FriendMode){CopyAddress(FriendAddressFor(HostPack),true);return;}
  CopyAddress(vpn.Checked?Vpn().ToString():"127.0.0.1",false);
 }
}
