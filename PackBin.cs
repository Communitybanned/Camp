using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using System.Text.RegularExpressions;

partial class Camp {
 const string BinRoot=".camp/removed-packs";
 static string DirectFolder(string parent,string name,bool exists){
  string root=Path.GetFullPath(parent);
  if(!Directory.Exists(root)||(File.GetAttributes(root)&FileAttributes.ReparsePoint)!=0||
     string.IsNullOrWhiteSpace(name)||name.Trim()!=name||name.EndsWith(".")||name.IndexOfAny(Path.GetInvalidFileNameChars())>=0)
   throw new IOException("Недопустимый путь к сборке.");
  string target=Path.GetFullPath(Path.Combine(root,name));
  if(!string.Equals(Path.GetDirectoryName(target),root,StringComparison.OrdinalIgnoreCase))throw new IOException("Проверь путь к сборке.");
  if(exists){
   if(!Directory.Exists(target)||(File.GetAttributes(target)&FileAttributes.ReparsePoint)!=0||!Directory.Exists(Path.Combine(target,"client","mods")))
    throw new IOException("Папка сборки отсутствует или является ссылкой.");
  }else if(Directory.Exists(target)||File.Exists(target))throw new IOException("Имя уже занято. Существующая сборка не изменена.");
  return target;
 }
 static void EnsureBin(){
  Directory.CreateDirectory(".camp");
  if((File.GetAttributes(".camp")&FileAttributes.ReparsePoint)!=0)throw new IOException("Ссылка вместо папки Camp.");
  Directory.CreateDirectory(BinRoot);
  if((File.GetAttributes(BinRoot)&FileAttributes.ReparsePoint)!=0)throw new IOException("Ссылка вместо корзины.");
 }
 static void MoveProfile(string name,string slot,bool restore){
  EnsureBin();
  if(!Regex.IsMatch(slot,@"\A\d{14}-[a-f0-9]{32}\z"))throw new IOException("Неверная запись корзины.");
  string box=Path.Combine(BinRoot,slot);
  if(!restore){
   if(Directory.Exists(box))throw new IOException("Запись уже существует.");
   Directory.CreateDirectory(box);
  }
  string live=DirectFolder("Packs",name,!restore),saved=DirectFolder(box,name,restore);
  string source=restore?saved:live,target=restore?live:saved;
  string key=restore?box+"/friend":".camp/friend",dest=restore?".camp/friend":box+"/friend";
  bool legacy=name=="CampFriends"&&File.Exists(key);
  if(legacy&&File.Exists(dest))throw new IOException("В Camp уже сохранён другой код CampFriends.");
  // OneDrive may briefly lock a newly created profile.
  for(int attempt=0;;attempt++){
   try{Directory.Move(source,target);break;}
   catch(IOException ex){
    int error=ex.HResult&65535;
    if(attempt>=4||(error!=5&&error!=32)||!Directory.Exists(source)||Directory.Exists(target))throw;
    System.Threading.Thread.Sleep(125);
   }
  }
  try{if(legacy)File.Move(key,dest);}
  catch{Directory.Move(target,source);throw;}
  if(restore)try{Directory.Delete(box,false);}catch(IOException){}
 }
 void CheckIdle(){
  if(managed!=null||backingUp||listener!=null||(game!=null&&!game.HasExited))
   throw new IOException("Сначала закрой игру, останови сервер и раздачу, дождись окончания резервного копирования.");
 }
 void RemovePack(string name){
  CheckIdle();
  if(!packs.Items.Contains(name))return;
  if(packs.Items.Count==1&&name=="Survival")throw new IOException("Это последняя сборка. Сначала создай другую.");
  string folder=DirectFolder("Packs",name,true);
  string details=Directory.Exists(Path.Combine(folder,"server"))?"В корзину попадёт и сервер этой сборки со всеми его мирами.":"Серверы вне папки сборки останутся на месте.";
  if(CampMessage.Show(this,"Переместить «"+name+"» в корзину Camp вместе с модами, настройками и сохранениями?\r\n\r\n"+details+"\r\n\r\nВосстановить можно в библиотеке. Место на диске пока не освободится.","Удаление сборки",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
  ArchivePack(name);
 }
 void ArchivePack(string name){
  CheckIdle();
  if(packs.Items.Count==1){
   if(Directory.Exists("Packs/Survival"))throw new IOException("Сначала создай другую сборку.");
   Directory.CreateDirectory("Packs/Survival/client/mods");packs.Items.Add("Survival");
  }
  MoveProfile(name,DateTime.Now.ToString("yyyyMMddHHmmss")+"-"+Guid.NewGuid().ToString("N"),false);
  if(packs.Text==name)packs.SelectedItem=packs.Items.Cast<string>().First(x=>x!=name);
  packs.Items.Remove(name);
  librarySearch.Clear();RefreshHome();
  status.Text="«"+name+"» в корзине сборок.";
 }
 void PackBin(){
  EnsureBin();
  using(var f=new Form{Text="Camp — Корзина сборок",BackColor=ink,ClientSize=new Size(570,340),FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false,StartPosition=FormStartPosition.CenterParent}){
   var entries=Directory.GetDirectories(BinRoot).Where(p=>Regex.IsMatch(Path.GetFileName(p),@"\A\d{14}-[a-f0-9]{32}\z")&&(File.GetAttributes(p)&FileAttributes.ReparsePoint)==0)
    .SelectMany(p=>Directory.GetDirectories(p)).Where(p=>Directory.Exists(p+"/client/mods")).OrderByDescending(p=>p).ToArray();
   Txt(f,entries.Length==0?"Корзина пуста":"Выбери сборку для восстановления",20,10,530,43,14,Color.White,true);
   var list=Put(f,new ListBox{BackColor=tile,ForeColor=Color.White,BorderStyle=BorderStyle.None,Font=new Font("Segoe UI",11)},20,62,530,188);
   DrawRows(list,false);
   foreach(string path in entries){
    string id=Path.GetFileName(Path.GetDirectoryName(path));
    list.Items.Add(id.Substring(6,2)+"."+id.Substring(4,2)+"."+id.Substring(0,4)+"   "+id.Substring(8,2)+":"+id.Substring(10,2)+"     "+Path.GetFileName(path));
   }
   if(entries.Length>0)list.SelectedIndex=0;
   Tap(f,"Открыть папку",20,273,158,43,()=>System.Diagnostics.Process.Start(Path.GetFullPath(BinRoot)));
   Tap(f,"Закрыть",190,273,130,43,()=>f.Close());
   Tap(f,"Восстановить",332,273,218,43,()=>f.DialogResult=DialogResult.OK,true).Enabled=entries.Length>0;
   if(Popup(f)!=DialogResult.OK||list.SelectedIndex<0)return;
   CheckIdle();
   string selected=entries[list.SelectedIndex],name=Path.GetFileName(selected);
   MoveProfile(name,Path.GetFileName(Path.GetDirectoryName(selected)),true);
   packs.Items.Add(name);packs.SelectedItem=name;librarySearch.Clear();RefreshHome();
   status.Text="Сборка «"+name+"» восстановлена.";
  }
 }
}
