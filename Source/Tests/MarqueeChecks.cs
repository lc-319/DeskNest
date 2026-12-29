using System;
using System.Linq;
using System.IO;
using System.Threading;
using System.Windows.Automation;
using System.Runtime.InteropServices;
using System.Collections.Generic;
using F=System.Windows.Forms;
using D=System.Drawing;
class MarqueeChecks {
 [DllImport("user32")]static extern void mouse_event(int flags,int a,int b,int c,int d);
 static void Drag(D.Point start,D.Point end,string key){
  if(!Native.Blank(start)||!Native.Blank(end))throw new Exception("obstructed");
  F.Cursor.Position=start;Thread.Sleep(90);
  if(F.Cursor.Position!=start||!Native.Blank(start))return;
  mouse_event(2,0,0,0,0);
  try{
   Thread.Sleep(60);
   for(int j=1;j<=26;j++){
    F.Cursor.Position=new D.Point(start.X+(end.X-start.X)*j/26,start.Y+(end.Y-start.Y)*j/26);Thread.Sleep(15);
   }
   Thread.Sleep(300);
  }finally{mouse_event(4,0,0,0,0);}
  Thread.Sleep(700);
  var list=AutomationElement.FromHandle(Native.Icons());
  var picked=((SelectionPattern)list.GetCurrentPattern(SelectionPattern.Pattern)).Current.GetSelection();
  Console.WriteLine("origin="+start+" count="+picked.Length+" only visible test item="+(picked.Length==1&&picked[0].Current.Name.StartsWith(key)));
 }
 [STAThread]static void Main(){
  var old=F.Cursor.Position;
  var key="DN-"+Guid.NewGuid().ToString("N").Substring(0,10);
  var path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),key+".txt");
  using(var file=new FileStream(path,FileMode.CreateNew,FileAccess.Write))using(var sw=new StreamWriter(file))sw.Write(key);
  try{
   Thread.Sleep(1350);
   var point=new D.Point(805,396);
   if(!Native.Blank(point)||!DesktopView.Drop(new[]{path},point,new HashSet<string>()))return;
   Thread.Sleep(2700);
   Console.WriteLine("test position="+new DesktopView().Read()[path]);
   Drag(new D.Point(1000,450),new D.Point(175,245),key);
   Drag(new D.Point(237,276),new D.Point(930,455),key);
   var blank=new D.Point(1000,450);
   if(Native.Blank(blank)){F.Cursor.Position=blank;Thread.Sleep(80);mouse_event(2,0,0,0,0);mouse_event(4,0,0,0,0);}
  }catch(Exception e){Console.WriteLine(e);}
  finally{F.Cursor.Position=old;if(File.Exists(path)&&File.ReadAllText(path)==key)File.Delete(path);}
 }
}
