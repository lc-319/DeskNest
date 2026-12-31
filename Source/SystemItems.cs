using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows.Threading;
using P=System.IntPtr;

internal partial class DesktopView {
 // SVGIO_ALLVIEW enumerates the actual Explorer desktop, not every namespace extension.
 internal static Dictionary<string,string> VisibleObjects(){
  var result=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
  var shell=current??(current=new DesktopView());
  var roots=new[]{Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory)};
  try{
   int n;shell.view.Count(2,out n);
   for(int i=0;i<n;i++){
    P pidl;shell.view.Item(i,out pidl);
    try{
     string path,name;
     if(pidl==P.Zero||SHGetNameFromIDList(pidl,0x80028000,out path)!=0||String.IsNullOrEmpty(path))throw new InvalidDataException();
     // The UsersFiles object can also expose its backing filesystem path.
     if(!Entry.IsVirtual(path)){
      if(Store.AtRoot(path,roots))continue;
      if(!String.Equals(path,Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),StringComparison.OrdinalIgnoreCase))throw new InvalidDataException();
      path="::{59031A47-3F72-44A7-89C5-5595FE6B30EE}";
     }
     Guid cls;
     if(!Guid.TryParseExact(path.Substring(2),"B",out cls)||SHGetNameFromIDList(pidl,0,out name)!=0||String.IsNullOrWhiteSpace(name))throw new InvalidDataException();
     result["::"+cls.ToString("B").ToUpperInvariant()]=name;
    }finally{Marshal.FreeCoTaskMem(pidl);}
   }
   int count;shell.view.Count(2,out count);if(count!=n)throw new IOException();
   return result;
  }catch{current=null;throw;}
 }
}
partial class Store {
 internal Func<Dictionary<string,string>> shellSource=DesktopView.VisibleObjects;
 internal bool shellFailed;
 internal bool UpdateShell(){
  if(!roots.Contains(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),StringComparer.OrdinalIgnoreCase))return false;
  Dictionary<string,string> fresh;
  try{fresh=shellSource();}
  catch{bool changed=!shellFailed;shellFailed=true;return changed;}
  bool dirty=shellFailed||items.Count(x=>x.Virtual)!=fresh.Count;
  shellFailed=false;
  items.RemoveAll(x=>x.Virtual&&!fresh.ContainsKey(x.path));
  foreach(var pair in fresh){
   Entry e;if(!history.TryGetValue(pair.Key,out e))history[pair.Key]=e=new Entry{path=pair.Key};
   if(e.title!=pair.Value)dirty=true;
   e.title=pair.Value;e.group=0;
   if(!items.Contains(e)){items.Add(e);dirty=true;}
  }
  if(dirty)Sort();
  return dirty;
 }
}
partial class Nest {
 readonly DispatcherTimer shellWatch=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromSeconds(6)};
 bool suspended;
 void WatchShell(){
  if(!manageDesktop)return;
  shellWatch.Tick+=(s,e)=>{
   if(busy||closing)return;
   if(db.UpdateShell()){Art.Clear();Refresh();}
  };
  shellWatch.Start();Exit+=(s,e)=>shellWatch.Stop();
 }
 void EnsureShell(){
  if(!manageDesktop||suspended==db.shellFailed)return;
  suspended=db.shellFailed;
  if(suspended){
   foreach(var d in desktops)d.Close();desktops.Clear();StopGuard();StartGuard(true);
  }else {StopGuard();Protect();}
 }
}
