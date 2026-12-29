using System;
using System.Drawing;


using F=System.Windows.Forms;

// An input-transparent overlay for the complete desktop selection.
sealed class Marquee:IDisposable {
 sealed class Layer:F.Form {
  protected override bool ShowWithoutActivation{get{return true;}}
  protected override F.CreateParams CreateParams{get{var cp=base.CreateParams;cp.ExStyle|=0x08000080|0x20|0x80000;return cp;}}
  public Layer(double alpha){
   FormBorderStyle=F.FormBorderStyle.None;ShowInTaskbar=false;StartPosition=F.FormStartPosition.Manual;
   AutoScaleMode=F.AutoScaleMode.None;BackColor=SystemColors.Highlight;Opacity=alpha;
  }
  public void PaintPart(Rectangle bounds,Region region,IntPtr behind){
   Bounds=bounds;Region=region;
   if(!Visible)Show();
   Native.SetWindowPos(Handle,behind,bounds.X,bounds.Y,bounds.Width,bounds.Height,0x10);
  }
 }
 Layer fill,edge;
 Rectangle last;
 internal bool selecting;
 internal void Begin(Point start,DropShield shield,Region holes){
  var hit=Native.WindowFromPoint(start);
  var local=shield.PointToClient(start);
  selecting=holes!=null&&holes.IsVisible(local)&&(hit==shield.Handle||Native.Blank(start,true));
  last=Rectangle.Empty;
 }
 internal void Draw(Point start,Point end,DropShield shield,Region holes){
  if(!selecting||holes==null)return;
  var box=Rectangle.FromLTRB(Math.Min(start.X,end.X),Math.Min(start.Y,end.Y),Math.Max(start.X,end.X)+1,Math.Max(start.Y,end.Y)+1);
  if(last==box)return;
  last=box;
  if(fill==null){fill=new Layer(0.20);edge=new Layer(0.998);}
  var interior=new Rectangle(1,1,Math.Max(0,box.Width-2),Math.Max(0,box.Height-2));
  var background=new Region(interior);
  var frame=new Region(new Rectangle(Point.Empty,box.Size));frame.Exclude(interior);
  fill.PaintPart(box,background,shield.Handle);edge.PaintPart(box,frame,shield.Handle);
 }
 internal void End(DropShield shield,Region holes,bool commit){
  if(fill!=null){fill.Hide();edge.Hide();}
  var box=last;last=Rectangle.Empty;
  bool update=selecting&&commit&&!box.IsEmpty&&holes!=null;
  selecting=false;
  if(!update)return;
  // Keep invisible desktop items out of subsequent Explorer commands.
  try{
   bool extend=(F.Control.ModifierKeys&(F.Keys.Control|F.Keys.Shift))!=0;
   DesktopView.SelectBox(box,shield.hidden,extend);
  }catch{}
 }
 public void Dispose(){if(fill!=null){fill.Dispose();edge.Dispose();}}
}
