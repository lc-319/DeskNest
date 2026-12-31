using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using System.Collections.Generic;
using System.Collections.Specialized;

partial class Island {
 internal HashSet<Entry> marked=new HashSet<Entry>();
 Border over;
 string DesktopPath{get{return db.roots[0];}}
 Brush Idle(Entry e){return marked.Contains(e)?selected:B("#01000000");}
 void Selection(){
  foreach(Border b in grid.Children.OfType<Border>().Where(x=>x.Tag is Entry))b.Background=Idle((Entry)b.Tag);
 }
 void Report(Exception ex){
  MessageBox.Show(this,ex.Message,"拾岛 · 文件操作",MessageBoxButton.OK,MessageBoxImage.Information);
 }
 internal void FileTask(Action action){
  app.busy=true;
  try{action();}catch(Exception ex){Report(ex);}finally{app.busy=false;}
 }
 internal void Rescan(){
  db.Scan();app.Refresh();
 }
 internal static DataObject Transfer(string[] files){
  var data=new DataObject();var list=new StringCollection();list.AddRange(files);
  data.SetFileDropList(list);
  data.SetData("Preferred DropEffect",new MemoryStream(BitConverter.GetBytes(1)));
  return data;
 }
 string[] Paths(Entry e){
  return marked.Contains(e)?db.items.Where(marked.Contains).Select(x=>x.path).ToArray():new[]{e.path};
 }
 void CopySelected(Entry e){
  var paths=Paths(e).Where(x=>!Entry.IsVirtual(x)).ToArray();
  if(paths.Length>0)FileTask(()=>Clipboard.SetDataObject(Transfer(paths),true));
 }
 internal void Paste(string dest){
  FileTask(()=>PasteData(Clipboard.GetDataObject(),dest));
 }
 internal void PasteData(IDataObject data,string dest){
  string[] paths=data==null?null:data.GetData(DataFormats.FileDrop,false) as string[];
  if(paths==null||paths.Length==0||paths.Any(Entry.IsVirtual))throw new IOException("剪贴板中没有可粘贴的文件或文件夹。");
  var effect=data.GetData("Preferred DropEffect",false) as MemoryStream;
  bool cut=effect!=null&&effect.Length>=4&&(BitConverter.ToInt32(effect.ToArray(),0)&2)!=0;
  // Explorer handles its cut ownership and clearing the clipboard after a move.
  var before=new HashSet<Entry>(db.items);
  if(cut)ShellFiles.Action(hwnd,dest,"paste");
  else ShellFiles.Copy(hwnd,paths,dest);
  RevealCopied(dest,before,null);
 }
 void RevealCopied(string dest,HashSet<Entry> before,Entry target){
  Rescan();
  if(!String.Equals(dest,DesktopPath,StringComparison.OrdinalIgnoreCase))return;
  var added=db.items.Where(x=>!before.Contains(x)).ToList();
  if(db.Selective&&added.Count>0){db.Collect(added);app.Refresh();}
  var firstNew=added.FirstOrDefault();
  if(firstNew==null)return;
  if(added.Count==1&&target!=null&&target.group==firstNew.group&&db.items.Contains(target)){
   db.Move(firstNew,target);app.Refresh();
  }
  foreach(var v in app.views){
   if(layout!=3)v.Select(firstNew.group);
   else if(!added.Any(x=>x.group==v.id))continue;
   else v.Select(v.id);
   foreach(var entry in added.Where(x=>x.group==v.page))v.marked.Add(entry);
   v.Selection();
   var box=v.grid.Children.OfType<Border>().FirstOrDefault(b=>v.marked.Contains((Entry)b.Tag));
   if(box!=null)box.BringIntoView();
  }
 }
 void ToggleBin(Entry e){
  if(db.Included(e))app.ReturnToDesktop(e);
  else CollectBin(e);
 }
 void CollectBin(Entry bin){
  db.Collect(new[]{bin});app.Refresh();
  var dest=app.views.FirstOrDefault(v=>v.id==0);
  if(dest==null)return;
  dest.Select(0);dest.marked.Add(bin);dest.Selection();
  var b=dest.grid.Children.OfType<Border>().FirstOrDefault(x=>x.Tag==bin);if(b!=null)b.BringIntoView();
 }
 static bool BinData(IDataObject data){
  try{
   var ms=data.GetData("Shell IDList Array",false) as MemoryStream;
   return ms!=null&&ms.Length<65536&&Recycle.IsBinDrop(ms.ToArray());
  }catch{return false;}
 }
 internal void SystemMenu(Entry e){
  if(!IsVisible||app.closing)return;
  marked.Clear();marked.Add(e);Selection();
  app.busy=true;int id=0;
  try{id=ShellFiles.Action(hwnd,e.path);}
  catch(Exception ex){if(e.Virtual){Report(ex);return;}id=0x7001;}
  finally{app.busy=false;}
  if(e.Virtual)return;
  if(id==0x7003)Paste(e.path);
  if(id==0x7001)Dispatcher.BeginInvoke(new Action(()=>ItemMenu(e)));
 }
 void ItemMenu(Entry e){
  if(e.Virtual){SystemMenu(e);return;}
  Menu(add=>{
   if(db.Selective)add(db.Stored(e.path)?"移回个人桌面":"移回桌面显示",()=>app.ReturnToDesktop(e),false);

   add("复制",()=>CopySelected(e),false);
   add("复制路径",()=>FileTask(()=>Clipboard.SetText(e.path)),false);
   if(e.group==1)add("粘贴到此文件夹",()=>Paste(e.path),false);
   add(e.pin?"取消固定":"固定到前面",()=>{e.pin=!e.pin;e.order=0;db.Sort();db.Save();app.Refresh();},e.pin);
   add("打开所在位置",()=>app.Launch(e,true),false);
   add("替换 SVG 图标",()=>Replace(e),false);
   add("Windows 右键菜单",()=>SystemMenu(e),false);
  });
 }
 void BackgroundMenu(){
  Menu(add=>{
   if(!db.Selective)add("拖入收纳",app.StartDragMode,false);
   else add("全部放回桌面",app.ReleaseAll,false);
   if(db.Selective)add("一键收纳",app.Gather,false);
   add("打开桌面文件夹",()=>FileTask(()=>System.Diagnostics.Process.Start("explorer.exe","\""+DesktopPath+"\"")),false);
   add("刷新",()=>{Art.Clear();Rescan();},false);
   app.Sorting(add);
   add("布局与外观",Options,false);
  });
 }
 Border Hit(DependencyObject o){
  while(o!=null&&o!=root){
   var box=o as Border;
   if(box!=null&&box.Tag is Entry)return box;
   o=o is Visual?VisualTreeHelper.GetParent(o):LogicalTreeHelper.GetParent(o);
  }
  return null;
 }
 void UnmarkDrop(){
  if(over!=null){over.BorderThickness=new Thickness(0);over.BorderBrush=null;over.Background=Idle((Entry)over.Tag);over=null;}
 }
 readonly DispatcherTimer edgeTimer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(185)};
 int direction;
 Border pinTarget;
 UIElement savedTab;
 Brush savedBrush;
 void PinHint(Entry e){
  if(!e.Virtual||marked.Count!=1||id!=0||tabs.Children.Count==0)return;
  pinTarget=tabs.Children[0] as Border;if(pinTarget==null)return;
  savedTab=pinTarget.Child;savedBrush=pinTarget.Background;
  pinTarget.Child=Text(e.pin?"取消固定":"固定",12,ink);
  pinTarget.Background=selected;
 }
 void ClearPinHint(){
  if(pinTarget==null)return;
  pinTarget.Child=savedTab;pinTarget.Background=savedBrush;
  pinTarget=null;savedTab=null;savedBrush=null;
 }
 void DragFeedback(DragEventArgs a,bool drop){
  a.Handled=true;a.Effects=DragDropEffects.None;
  var box=Hit(a.OriginalSource as DependencyObject);
  var target=box==null?null:box.Tag as Entry;
  var from=app.dragged;
  bool internalDrag=from!=null;
  if(pinTarget!=null&&from!=null&&from.Virtual){
   bool hit=new Rect(pinTarget.RenderSize).Contains(a.GetPosition(pinTarget));
   pinTarget.Background=hit?B("#90529DFF"):selected;
   if(hit){
    UnmarkDrop();edgeTimer.Stop();a.Effects=DragDropEffects.Copy;
    if(drop){
     from.pin=!from.pin;from.order=0;db.Sort();db.Save();app.Refresh();
     var moved=grid.Children.OfType<Border>().FirstOrDefault(x=>x.Tag==from);
     if(moved!=null)moved.BringIntoView();
    }
    return;
   }
  }
  bool copyInto=target!=null&&target.group==1&&(!internalDrag||from.group!=1);
  bool after=false,swap=false,reorder=false;
  var selectedItems=app.dragSelection;
  if(internalDrag&&!copyInto&&(page==from.group||page==3)&&selectedItems!=null){
   // Map the entire cell, including its margin, to one insertion point.
   var p=a.GetPosition(grid);
   if(p.X>=0&&p.Y>=0&&p.X<cols*cell&&a.GetPosition(scroll).Y>=0&&a.GetPosition(scroll).Y<scroll.ActualHeight){
    int slot=(int)(p.Y/cell)*cols+(int)(p.X/cell);
    var cells=grid.Children.OfType<Border>().Where(b=>b.Tag is Entry).ToArray();
    box=slot<cells.Length?cells[slot]:cells.LastOrDefault(b=>((Entry)b.Tag).group==from.group&&((Entry)b.Tag).pin==from.pin&&!selectedItems.Contains((Entry)b.Tag));
    target=box==null?null:(Entry)box.Tag;
    if(target!=null&&target.group==from.group&&target.pin==from.pin&&!selectedItems.Contains(target)&&selectedItems.All(x=>x.group==from.group&&x.pin==from.pin)){
     reorder=true;
     after=slot>=cells.Length||a.GetPosition(box).X>=box.ActualWidth/2;
     swap=slot<cells.Length&&selectedItems.Length==1&&(a.KeyStates&DragDropKeyStates.ShiftKey)!=0;
    }
   }
  }
  UnmarkDrop();
  if(drop){edgeTimer.Stop();app.pendingOutside=false;}
  else{
   double y=a.GetPosition(scroll).Y;
   direction=y<15?-1:y>scroll.ActualHeight-15?1:0;
   if(direction==0)edgeTimer.Stop();else if(!edgeTimer.IsEnabled)edgeTimer.Start();
  }
  if(!internalDrag&&db.Selective&&app.moving!=null&&app.moving.Any(x=>x.Virtual)){a.Effects=DragDropEffects.Copy;if(drop){db.Collect(app.moving);app.Refresh();}return;}
  if(!internalDrag&&db.Selective&&a.Data.GetDataPresent("Shell IDList Array",false)&&BinData(a.Data)){
   var bin=db.items.FirstOrDefault(e=>e.Bin);
   if(bin==null)return;
   a.Effects=(a.AllowedEffects&DragDropEffects.Link)!=0?DragDropEffects.Link:a.AllowedEffects&DragDropEffects.Copy;
   if(drop&&a.Effects!=DragDropEffects.None)CollectBin(bin);
   return;
  }
  if(internalDrag&&selectedItems!=null&&selectedItems.Any(x=>x.Virtual)&&copyInto)return;
  if((!(internalDrag&&selectedItems!=null&&selectedItems.Any(x=>x.Virtual))&&!a.Data.GetDataPresent(DataFormats.FileDrop,false))||(a.AllowedEffects&DragDropEffects.Copy)==0)return;
  if(internalDrag&&!reorder&&!copyInto)return;
  a.Effects=DragDropEffects.Copy;
  if(!drop){
   if(reorder&&!swap){
    over=box;over.BorderBrush=B(dark?"#FF72C7FF":"#FF0067C0");
    over.BorderThickness=after?new Thickness(0,0,3,0):new Thickness(3,0,0,0);
   }else if(box!=null&&(swap||copyInto)){over=box;over.Background=B(dark?"#605BB4FC":"#604389FF");}
   return;
  }
  if(reorder){
   if(swap)db.Swap(from,target);else db.InsertSelection(selectedItems,target,after);
   foreach(var v in app.views)v.Fill();
   var focus=grid.Children.OfType<Border>().FirstOrDefault(b=>b.Tag==from);
   if(focus!=null)focus.BringIntoView();
   return;
  }
  try{
   var incoming=a.Data.GetData(DataFormats.FileDrop,false) as string[];
   if(incoming==null||incoming.Length==0||incoming.Any(Entry.IsVirtual)){a.Effects=DragDropEffects.None;return;}
   string dest=copyInto?target.path:DesktopPath;
   if(!internalDrag&&incoming.Any(db.Stored)){a.Effects=DragDropEffects.None;return;}
   if(!internalDrag&&incoming.Any(p=>Store.AtRoot(p,db.roots))){
    db.Scan();
    var localPaths=new HashSet<string>(incoming.Where(p=>Store.AtRoot(p,db.roots)).Select(Path.GetFullPath),StringComparer.OrdinalIgnoreCase);
    var local=db.items.Where(x=>localPaths.Contains(x.path)).ToList();
    // Never pass an unrecognized desktop path through to the external copy route.
    if(local.Count!=localPaths.Count){a.Effects=DragDropEffects.None;return;}
    if(db.Selective){
     db.Take(local);app.Refresh();
     if(layout!=3)Select(local[0].group);
    }
    incoming=incoming.Where(p=>!Store.AtRoot(p,db.roots)).ToArray();
    if(incoming.Length==0)return;
   }
   var before=new HashSet<Entry>(db.items);
   if(!ShellFiles.Copy(hwnd,incoming,dest)){a.Effects=DragDropEffects.None;return;}
   RevealCopied(dest,before,target);
  }catch(Exception ex){a.Effects=DragDropEffects.None;Report(ex);}
 }
 void EnableFiles(){
  // One alpha step keeps the empty area of a fully transparent layered window hit-testable.
  Background=B("#01000000");root.AllowDrop=true;root.Focusable=true;
  root.PreviewDragEnter+=(s,a)=>DragFeedback(a,false);
  root.PreviewDragOver+=(s,a)=>DragFeedback(a,false);
  root.PreviewDragLeave+=(s,a)=>{UnmarkDrop();edgeTimer.Stop();};
  root.PreviewDrop+=(s,a)=>DragFeedback(a,true);
  edgeTimer.Tick+=(s,e)=>scroll.ScrollToVerticalOffset(scroll.VerticalOffset+cell*direction);
  Closed+=(s,e)=>edgeTimer.Stop();
  root.MouseRightButtonUp+=(s,a)=>{
   if(a.Handled||search.IsMouseOver)return;
   a.Handled=true;BackgroundMenu();
  };
  root.PreviewMouseLeftButtonDown+=(s,a)=>{
   if(Hit(a.OriginalSource as DependencyObject)==null){marked.Clear();Selection();}
  };
  PreviewKeyDown+=(s,a)=>{
   if(search.IsKeyboardFocusWithin)return;
   if(Keyboard.Modifiers==ModifierKeys.Control){
    if(a.Key==Key.V){a.Handled=true;Paste(DesktopPath);}
    if(a.Key==Key.A){a.Handled=true;foreach(var b in grid.Children.OfType<Border>().Where(x=>x.Tag is Entry))marked.Add((Entry)b.Tag);Selection();}
    if(a.Key==Key.C&&marked.Count>0){a.Handled=true;CopySelected(marked.First());}
    if(a.Key==Key.X&&marked.Count==1&&!marked.First().Virtual){a.Handled=true;FileTask(()=>ShellFiles.Action(hwnd,marked.First().path,"cut"));}
   }
   if(a.Key==Key.F5){a.Handled=true;Rescan();}
   if(a.Key==Key.Apps){a.Handled=true;if(marked.Count==1)SystemMenu(marked.First());else BackgroundMenu();}
  };
 }
 void BindItem(Border box,Entry e){
  box.Tag=e;box.Background=Idle(e);
  box.MouseRightButtonUp+=(s,a)=>{
   a.Handled=true;
   if(!e.Virtual&&marked.Count>1&&marked.Contains(e)){
    Menu(add=>add("复制所选 "+marked.Count+" 项",()=>CopySelected(e),false));return;
   }
   if(!e.Virtual&&Keyboard.Modifiers==ModifierKeys.Shift)ItemMenu(e);
   else Dispatcher.BeginInvoke(new Action(()=>SystemMenu(e)));
  };
  Point start=new Point();bool pressed=false;
  box.MouseLeftButtonDown+=(s,a)=>{
   a.Handled=true;Keyboard.Focus(root);
   if((Keyboard.Modifiers&ModifierKeys.Control)!=0){
    if(!marked.Add(e))marked.Remove(e);
    Selection();return;
   }
   if(!marked.Contains(e)){marked.Clear();marked.Add(e);Selection();}
   start=a.GetPosition(box);pressed=box.CaptureMouse();
  };
  box.LostMouseCapture+=(s,a)=>pressed=false;
  box.MouseMove+=(s,a)=>{
   if(!pressed||a.LeftButton!=MouseButtonState.Pressed||(a.GetPosition(box)-start).Length<=6)return;
   pressed=false;box.ReleaseMouseCapture();app.busy=true;app.dragged=e;app.dragSelection=marked.ToArray();
   try{
    PinHint(e);var paths=Paths(e);
    bool release=false;System.Drawing.Point landing=new System.Drawing.Point();
    QueryContinueDragEventHandler returning=(sender,q)=>{
     if(q.EscapePressed||(q.KeyStates&DragDropKeyStates.LeftMouseButton)!=0)return;
     var cursor=System.Windows.Forms.Cursor.Position;
     // Stop Explorer before it can copy a desktop item back onto itself.
     // Only selective mode interprets this cancellation as a request to put it back.
     if(db.Selective){
      if(app.views.Any(view=>view.ContainsPoint(cursor))||!Native.Blank(cursor))return;
      landing=cursor;release=true;
     }else if(!Native.DesktopDrop(cursor))return;
     q.Action=DragAction.Cancel;q.Handled=true;
    };
    box.PreviewQueryContinueDrag+=returning;
    var payload=paths.Any(Entry.IsVirtual)?new DataObject("DeskNest.Recycle",new MemoryStream(new byte[]{1})):Transfer(paths.Where(x=>!Entry.IsVirtual(x)).ToArray());
    try{DragDrop.DoDragDrop(box,payload,DragDropEffects.Copy);}
    finally{box.PreviewQueryContinueDrag-=returning;}
    if(release){
     var returningPaths=new[]{e.path}.Concat(paths.Where(x=>x!=e.path)).ToArray();
     var entries=returningPaths.Select(p=>db.items.First(x=>String.Equals(x.path,p,StringComparison.OrdinalIgnoreCase))).ToArray();
     app.PutBack(entries,landing);
    }
   }catch(Exception ex){Report(ex);}
   finally{
    ClearPinHint();app.dragged=null;app.dragSelection=null;app.busy=false;app.pendingOutside=false;
    foreach(var v in app.views){v.UnmarkDrop();v.edgeTimer.Stop();}
    marked.Clear();Selection();
   }
  };
  box.MouseLeftButtonUp+=(s,a)=>{
   if(!pressed)return;
   a.Handled=true;pressed=false;box.ReleaseMouseCapture();
   if(box.IsMouseOver)app.Launch(e,false);
  };
 }
}
