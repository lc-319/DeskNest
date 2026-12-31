using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

using System.Windows.Media.Animation;

partial class Island {

 Frost frost;
 internal string FrostError="";
 internal bool IsBlack {get{return black;}}
 internal int Transparency {get{return Math.Max(0,Math.Min(100,db.Get(key+(black?"blackAlpha":"whiteAlpha"),db.Get(key+"transparency",65))));}}
 internal bool Motion {get{return db.Get("motion",1)==1&&SystemParameters.ClientAreaAnimation;}}
 static readonly DependencyProperty ShadeProperty=DependencyProperty.Register("Shade",typeof(double),typeof(Island),
  new PropertyMetadata(-1.0,(o,e)=>((Island)o).PaintShade((double)e.NewValue)));
 double blurAmount;
 internal void Tint(){
  double alpha=1-Transparency/100.0;
  double current=(double)GetValue(ShadeProperty);
  if(current==alpha){PaintShade(alpha);return;}
  if(current<0||!Motion){BeginAnimation(ShadeProperty,null);SetValue(ShadeProperty,alpha);return;}
  SetValue(ShadeProperty,alpha);
  BeginAnimation(ShadeProperty,new DoubleAnimation(current,alpha,TimeSpan.FromMilliseconds(95)){
   EasingFunction=new QuadraticEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop});
 }
 void PaintShade(double alpha){
  if(alpha<0||root==null)return;
  var tint=new SolidColorBrush(black?Colors.Black:Colors.White){Opacity=alpha};
  tint.Freeze();root.Background=tint;
  bool outline=db.Get(key+"outline")==1;
  root.BorderBrush=outline?B(dark?"#58FFFFFF":"#52000000"):Brushes.Transparent;
  double mix=Math.Min(1,alpha/.45);
  double strength=db.Get(key+"blur",1)==1&&!SystemParameters.HighContrast?mix*mix*(3-2*mix):0;
  blurAmount=strength;
  try{
   if(frost==null&&strength>0&&FrostError==""){
    frost=new Frost(hwnd,(int)Math.Round(Width*scale),(int)Math.Round(Height*scale),scale);
    LocationChanged+=(s,e)=>frost.Sync();
    Activated+=(s,e)=>frost.Sync();
    Deactivated+=(s,e)=>frost.Sync();
    Closed+=(s,e)=>frost.Dispose();
   }
   if(frost!=null)frost.Set((float)(strength*root.Opacity));
  }catch(Exception ex){FrostError=ex.ToString();}
 }
 MenuItem blurOption;
 void UpdateBlurOption(){
  if(blurOption==null)return;
  string reason=SystemParameters.HighContrast?"高对比度":FrostError!=""?"系统不可用":Transparency==100?"完全透明":Transparency==0?"纯色背景":"";
  blurOption.IsEnabled=reason=="";
  blurOption.Opacity=reason==""?1:.6;
  blurOption.Header=reason==""?"背景模糊":"背景模糊 · "+reason+"时无效";
 }
 internal Slider slider;
 void AddSlider(ContextMenu m){
  var stack=new StackPanel{Width=208,Margin=new Thickness(2,4,4,3)};
  var row=new DockPanel();
  var value=Text(Transparency+"%",13,ink);DockPanel.SetDock(value,Dock.Right);row.Children.Add(value);
  row.Children.Add(Text(black?"黑色背景 · 透明度":"白色背景 · 透明度",13,ink));stack.Children.Add(row);
  slider=new Slider{Minimum=0,Maximum=100,Value=Transparency,TickFrequency=1,IsSnapToTickEnabled=true,
   SmallChange=1,LargeChange=10,IsMoveToPointEnabled=true,Margin=new Thickness(0,6,0,0),Height=24};
  System.Windows.Automation.AutomationProperties.SetName(slider,"背景透明度");
  slider.ValueChanged+=(s,e)=>{int n=(int)Math.Round(slider.Value);app.Transparency(n);UpdateBlurOption();value.Text=n+"%";};
  slider.PreviewMouseWheel+=(s,e)=>{slider.Value+=Math.Sign(e.Delta);e.Handled=true;};
  stack.Children.Add(slider);
  var labels=new DockPanel();var right=Text("完全透明",11,muted);
  DockPanel.SetDock(right,Dock.Right);labels.Children.Add(right);labels.Children.Add(Text(black?"纯黑":"纯白",11,muted));stack.Children.Add(labels);
  m.Items.Add(new MenuItem{Header=stack,StaysOpenOnClick=true,Padding=new Thickness(4)});
  m.Items.Add(new Separator());
 }
 readonly ScaleTransform zoom=new ScaleTransform();
 readonly TranslateTransform shift=new TranslateTransform();
 internal int Frames{get;private set;}
 int generation;
 bool opening;
 void Count(object sender,EventArgs args){Frames++;if(frost!=null)frost.Set((float)(blurAmount*root.Opacity));}
 void ClearClocks(){
  CompositionTarget.Rendering-=Count;
  ++generation;
  root.BeginAnimation(OpacityProperty,null);
  zoom.BeginAnimation(ScaleTransform.ScaleXProperty,null);
  zoom.BeginAnimation(ScaleTransform.ScaleYProperty,null);
  shift.BeginAnimation(TranslateTransform.XProperty,null);
  shift.BeginAnimation(TranslateTransform.YProperty,null);
 }
 void FinishOpening(){if(opening){ClearClocks();root.Opacity=1;if(frost!=null)frost.Set((float)blurAmount);}}
 void ClosedMotion(object sender,EventArgs e){ClearClocks();}
 static DoubleAnimationUsingKeyFrames Tween(double start,double end,int ms,int wait,bool enter,bool fade){
  var duration=TimeSpan.FromMilliseconds(ms);
  var a=new DoubleAnimationUsingKeyFrames{Duration=duration,BeginTime=TimeSpan.FromMilliseconds(wait)};
  var spline=fade?new KeySpline(.33,0,.67,1):enter?new KeySpline(0,0,0,1):new KeySpline(1,0,1,1);
  a.KeyFrames.Add(new LinearDoubleKeyFrame(start,KeyTime.FromPercent(0)));
  a.KeyFrames.Add(new SplineDoubleKeyFrame(end,KeyTime.FromPercent(1),spline));
  return a;
 }
 public void Animate(bool open,Action done=null){
  if(frost!=null){frost.Set((float)(blurAmount*root.Opacity));frost.Sync();}
  double opacity=root.Opacity,scaleNow=zoom.ScaleX,xNow=shift.X,yNow=shift.Y;
  ClearClocks();opening=open;
  if(!Motion){root.Opacity=open?1:0;if(done!=null)done();return;}
  Closed-=ClosedMotion;Closed+=ClosedMotion;
  int token=generation,ms=open?250:167;
  int wait=layout==3?(open?id*24:(2-id)*14):0;
  bool left=db.Get("left")==1;
  double scaleStart=new[]{.963,1,.924,.955}[layout];
  double x=layout==1?(left?-1:1)*52:0;
  double y=new[]{32,0,8,23}[layout];
  var transforms=new TransformGroup();transforms.Children.Add(zoom);transforms.Children.Add(shift);
  root.RenderTransform=transforms;
  root.RenderTransformOrigin=new Point(layout==1?(left?0:1):.5,layout==0?1:.5);
  root.Opacity=open?0:opacity;
  int fadeTime=open?167:ms;
  var move=Tween(open?y:yNow,open?0:y,ms,wait,open,false);
  move.Completed+=(s,e)=>{
   if(token!=generation)return;
   ClearClocks();root.Opacity=open?1:0;if(frost!=null)frost.Set((float)(blurAmount*root.Opacity));
   if(done!=null)done();
  };
  Frames=0;CompositionTarget.Rendering+=Count;
  root.BeginAnimation(OpacityProperty,Tween(open?0:opacity,open?1:0,fadeTime,wait,open,true));
  zoom.BeginAnimation(ScaleTransform.ScaleXProperty,Tween(open?scaleStart:scaleNow,open?1:scaleStart,ms,wait,open,false));
  zoom.BeginAnimation(ScaleTransform.ScaleYProperty,Tween(open?scaleStart:scaleNow,open?1:scaleStart,ms,wait,open,false));
  shift.BeginAnimation(TranslateTransform.XProperty,Tween(open?x:xNow,open?0:x,ms,wait,open,false));
  shift.BeginAnimation(TranslateTransform.YProperty,move);
 }
}
