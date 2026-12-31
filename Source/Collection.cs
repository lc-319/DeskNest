using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using System.IO;

partial class Nest {
 bool manageDesktop;
 void WatchStorage(){
  foreach(string path in db.WatchRoots())try{
   if(watchers.Any(w=>String.Equals(w.Path,path,StringComparison.OrdinalIgnoreCase)))continue;
   var watcher=new FileSystemWatcher(path);watchers.Add(watcher);
   watcher.Created+=Change;watcher.Deleted+=Change;watcher.Renamed+=Change;watcher.Changed+=Change;watcher.EnableRaisingEvents=true;
  }catch{}
 }
 void StorageAction(Action change){
  try{change();}
  catch(Exception ex){MessageBox.Show(ex.Message,"拾岛 · 收纳",MessageBoxButton.OK,MessageBoxImage.Information);}
  finally{WatchStorage();db.Scan();Refresh();}
 }
 public void StorageMenu(Action<string,Action,bool> add){
  if(db.items.Any(x=>db.Stored(x.path)))add("查看旧版收纳文件",()=>StorageAction(()=>System.Diagnostics.Process.Start("explorer.exe","\""+db.Vault+"\"")),false);
 }
 public void PutBack(Entry[] entries,System.Drawing.Point landing){
  db.Release(entries);Place(entries,landing);foreach(var v in views)v.Fill();
 }
 public void CollectionMode(bool selective){
  bool change=selective!=db.Selective;
  db.Set("selective",selective?1:0);
  if(change){Protect();if(views.Count>0)Open();}
  Refresh();
 }
 public void ReturnToDesktop(Entry e){
  StorageAction(()=>db.Release(new[]{e}));
 }
 public void Gather(){
  db.Scan();
  if(db.Selective){StorageAction(()=>db.Take(db.items));}
  Refresh();
  if(views.Count==0)Open();
  if(views.Count>0)views[0].Gathered(db.items.Count);
 }
 public void StartDragMode(){
  if(busy)return;
  db.Scan();CollectionMode(true);
  if(views.Count==0||closing)Open();
 }
 public void ReleaseAll(){
  StorageAction(()=>{db.Release(db.items);db.chosen.Clear();db.Save();});
 }
}
partial class Island {
 TextBlock gatherText;
 DispatcherTimer notice;
 internal void Gathered(int count){
  if(gatherText==null)return;
  if(notice!=null)notice.Stop();
  gatherText.Text=layout==3||Width<425?"✓":"已收纳 "+count+" 项";
  notice=new DispatcherTimer{Interval=TimeSpan.FromSeconds(1.6)};
  notice.Tick+=(s,e)=>{notice.Stop();gatherText.Text=Width<425?"\uE896":"一键收纳";};notice.Start();
 }
}
