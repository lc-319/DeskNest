using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.ComponentModel;

partial class Store {
 // Isolated test stores never read or write the user's actual collection.
 string StorageHome{
  get{
   string live=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"DeskNest4");
   string parent=String.Equals(dir,live,StringComparison.OrdinalIgnoreCase)?Environment.GetFolderPath(Environment.SpecialFolder.UserProfile):dir;
   return Path.Combine(parent,"DeskNest Files");
  }
 }
 public string Vault{get{return Path.Combine(StorageHome,"Items");}}
 string Marker{get{return Path.Combine(StorageHome,"origin.txt");}}
 public bool Moving{get{return Get("moveItems")==1;}}
 static bool Same(string a,string b){return String.Equals(a,b,StringComparison.OrdinalIgnoreCase);}
 static bool Regular(string p){return (File.GetAttributes(p)&FileAttributes.ReparsePoint)==0;}
 public bool Stored(string path){return !String.IsNullOrEmpty(path)&&!Entry.IsVirtual(path)&&Same(Path.GetDirectoryName(path),Vault);}
 public bool Personal(string path){return !String.IsNullOrEmpty(path)&&!Entry.IsVirtual(path)&&Same(Path.GetDirectoryName(path),roots[0]);}
 bool Ready(){
  return Directory.Exists(StorageHome)&&Regular(StorageHome)&&File.Exists(Marker)&&Regular(Marker)
   &&Same(File.ReadAllText(Marker),roots[0])&&Directory.Exists(Vault)&&Regular(Vault);
 }
 public IEnumerable<string> WatchRoots(){
  bool ok=false;try{ok=Ready();}catch{}
  return ok?roots.Concat(new[]{Vault}):roots;
 }
 public void EnsureVault(){
  if(!Same(Path.GetPathRoot(roots[0]),Path.GetPathRoot(Vault))||!Directory.Exists(roots[0])||!Regular(roots[0]))
   throw new IOException("桌面与收纳目录必须在同一磁盘，且不能是重定向链接。");
  if(!Directory.Exists(StorageHome)){
   Directory.CreateDirectory(StorageHome);
   if(!Regular(StorageHome))throw new IOException("收纳目录不能是链接。");
   using(var file=new FileStream(Marker,FileMode.CreateNew,FileAccess.Write))
   using(var writer=new StreamWriter(file))writer.Write(roots[0]);
  }
  if(!Regular(StorageHome)||!File.Exists(Marker)||!Regular(Marker)||!Same(File.ReadAllText(Marker),roots[0]))
   throw new IOException("收纳目录已存在且来源不匹配。未移动文件。");
  Directory.CreateDirectory(Vault);
  if(!Ready())throw new IOException("无法确认收纳目录。");
 }
 // No REPLACE_EXISTING, no COPY_ALLOWED. Only same-volume renames can succeed.
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
 static extern bool MoveFileEx(string from,string to,uint flags);
 static void Rename(string source,string dest){
  if(!MoveFileEx(source,dest,8)){
   int code=Marshal.GetLastWin32Error();
   throw new IOException(Path.GetFileName(source)+"  "+new Win32Exception(code).Message);
  }
 }
 public void Transfer(IEnumerable<Entry> entries,bool into){
  var set=entries.Distinct().ToArray();
  if(set.Length==0)return;
  EnsureVault();
  string target=into?Vault:roots[0];
  var plans=set.Select(e=>new{item=e,src=e.path,dst=Path.Combine(target,Path.GetFileName(e.path))}).ToArray();
  string exe=System.Diagnostics.Process.GetCurrentProcess().MainModule.FileName;
  foreach(var p in plans){
   if(!items.Contains(p.item)||!(into?Personal(p.src):Stored(p.src))||!Regular(p.src)
     ||Same(exe,p.src)||exe.StartsWith(p.src+"\\",StringComparison.OrdinalIgnoreCase))
    throw new IOException("不能移动此项目："+Path.GetFileName(p.src));
   if(File.Exists(p.dst)||Directory.Exists(p.dst))
    throw new IOException("目标目录已有同名项目，未覆盖。请先处理重名："+Path.GetFileName(p.src));
  }
  // Validate write access before moving. Contents of Items are discoverable
  // after interruption even if the stats file was not committed yet.
  Commit();
  int done=0;
  try{
   foreach(var p in plans){Rename(p.src,p.dst);done++;}
  }catch{
   bool incomplete=false;
   while(done>0){var p=plans[--done];try{Rename(p.dst,p.src);}catch{incomplete=true;}}
   Scan();
   if(incomplete)throw new IOException("部分项目无法原路退回，请检查桌面及 "+Vault);
   throw;
  }
  foreach(var p in plans){
   chosen.Remove(p.src);chosen.Remove(p.dst);history.Remove(p.src);
   p.item.path=p.dst;history[p.dst]=p.item;
  }
  Commit();
 }
 public void Take(IEnumerable<Entry> entries){
  var all=entries.ToArray();
  if(Moving&&Selective)Transfer(all.Where(x=>Personal(x.path)),true);
  Collect(all.Where(x=>!Stored(x.path)));
 }
 public void Release(IEnumerable<Entry> entries){
  var all=entries.ToArray();
  Transfer(all.Where(x=>Stored(x.path)),false);
  foreach(var e in all)chosen.Remove(e.path);
  Save();
 }
}
