using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using System.Runtime.CompilerServices;
partial class Camp {
 static readonly string[] localeIds={"ru","en","es","pt","de","zh"};
 static readonly string[] languageNames={"Русский","English","Español","Português (Brasil)","Deutsch","简体中文"};
 static readonly Dictionary<string,string[]> words=LoadWords();
 static readonly ConditionalWeakTable<Control,Translation> translations=new ConditionalWeakTable<Control,Translation>();
 sealed class Translation {public string source;public bool changing;}
 const string localeFile=".camp/language.txt";
 static int locale;
 static Dictionary<string,string[]> LoadWords(){
  var map=new Dictionary<string,string[]>(StringComparer.Ordinal);
  using(var reader=new StreamReader(typeof(Camp).Assembly.GetManifestResourceStream("Languages.txt"))){
   string line;
   while((line=reader.ReadLine())!=null){
    if(line.Trim()=="")continue;
    var parts=line.Split('|');
    if(parts.Length!=localeIds.Length||parts.Any(string.IsNullOrWhiteSpace))throw new InvalidDataException(line);
    map.Add(parts[0],parts);
   }
  }
  return map;
 }
 static int ReadLanguage(){
  string value=System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
  try{if(File.Exists(localeFile))value=File.ReadAllText(localeFile).Trim();}
  catch(IOException){}catch(UnauthorizedAccessException){}
  return Math.Max(0,Array.IndexOf(localeIds,value));
 }
 static string Tr(string s){
  if(locale==0||string.IsNullOrEmpty(s))return s;
  string[] row;
  if(words.TryGetValue(s,out row))return row[locale];
  if(s.StartsWith("Авто: ")||s.StartsWith("ОЗУ ПК: "))return s.Replace("Авто",Tr("Авто")).Replace("ОЗУ ПК",Tr("ОЗУ ПК")).Replace("ГБ",Tr("ГБ")).Replace("потоков",Tr("потоков"));
  foreach(string prefix in new[]{"  ","★ ","• ","Camp   /   "})
   if(s.StartsWith(prefix,StringComparison.Ordinal)&&words.TryGetValue(s.Substring(prefix.Length),out row))return prefix+row[locale];
  foreach(string key in new[]{"Установлено:","В папке:","Анализатор","В сети","Мир","Продолжить","Память Minecraft","При запуске:","Мой сервер","Сервер друга"})
   if(s.StartsWith(key+" ",StringComparison.Ordinal))return words[key][locale]+s.Substring(key.Length);
  return s;
 }
 static void RenderTranslation(Control c,Translation t){
  t.changing=true;
  try{c.Text=Tr(t.source);}finally{t.changing=false;}
 }
 static void BindTranslation(Control c){
  if(!(c is Label||c is Button||c is CheckBox))return;
  Translation existing;if(translations.TryGetValue(c,out existing))return;
  var t=new Translation{source=c.Text};
  translations.Add(c,t);
  c.TextChanged+=TranslationChanged;
  RenderTranslation(c,t);
 }
 static void TranslationChanged(object sender,EventArgs e){
  var c=(Control)sender;Translation t;
  if(!translations.TryGetValue(c,out t)||t.changing)return;
  t.source=c.Text;RenderTranslation(c,t);
 }
 static T Literal<T>(T c,string value) where T:Control{
  c.TextChanged-=TranslationChanged;translations.Remove(c);c.Text=value;return c;
 }
 static void TranslateTree(Control root){
  Translation t;
  if(translations.TryGetValue(root,out t))RenderTranslation(root,t);
  foreach(Control child in root.Controls)TranslateTree(child);
 }
 static string[] SortLabels(){return new[]{"★ Избранные","По названию","Время игры","Недавние","По размеру"}.Select(Tr).ToArray();}
 void SelectLanguage(int index){
  if(index<0||index>=localeIds.Length)return;
  Directory.CreateDirectory(".camp");
  File.WriteAllText(localeFile,localeIds[index]);
  const string placeholder="Здесь появится журнал сервера, запущенного через Camp.";
  bool emptyLog=managed==null&&console.Text==Tr(placeholder);
  locale=index;cachedPlayer=null;TranslateTree(this);
  if(emptyLog)console.Text=Tr(placeholder);
  var labels=SortLabels();
  for(int i=0;i<order.Items.Count;i++)order.Items[i]=labels[i];
  LoadMods();RefreshHome();Probe();
 }
 void LanguageMenu(Form owner){
  using(var f=new Form{Text="Язык интерфейса",Font=Font,BackColor=ink,ClientSize=new Size(424,260)}){
   for(int i=0;i<languageNames.Length;i++){
    int choice=i;
    Tap(f,(i==locale?"✓ ":"")+languageNames[i],16+i%2*199,17+i/2*79,190,64,()=>{
     SelectLanguage(choice);TranslateTree(owner);f.Close();
    },i==locale);
   }
   Popup(f);
  }
 }
}
