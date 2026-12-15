using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace EurekaDock;

// This preview never launches an application. It reuses the Dock's actual
// hover response, launch curve and premultiplied perspective reflection.
internal sealed class IconPreview:FrameworkElement {
 readonly BitmapSource icon;
 readonly IconReflection reflection;
 readonly HoverResponse hover=new();
 readonly Stopwatch clock=Stopwatch.StartNew();
 readonly LinearGradientBrush backdrop=new(Color.FromRgb(97,132,167),Color.FromRgb(50,57,84),32);
 bool rendering;
 double last,began=-10;
 internal bool Animating=>rendering;
 internal IconPreview(){
  Height=165;Margin=new Thickness(0,2,0,8);Focusable=true;Cursor=Cursors.Hand;
  using var product=App.ProductIcon(96);
  icon=Imaging.CreateBitmapSourceFromHIcon(product.Handle,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());icon.Freeze();
  reflection=new IconReflection(icon);backdrop.Freeze();
  AutomationProperties.SetName(this,L.P("预览图标效果","Preview icon effects"));
  MouseMove+=(_,_)=>Wake();MouseLeave+=(_,_)=>Wake();
  MouseLeftButtonUp+=(_,e)=>{Play();e.Handled=true;};
  KeyDown+=(_,e)=>{if(e.Key is Key.Space or Key.Enter){Play();e.Handled=true;}};
  IsKeyboardFocusedChanged+=(_,_)=>InvalidateVisual();
  Unloaded+=(_,_)=>Stop();
 }
 internal void Play(){began=clock.Elapsed.TotalSeconds;Wake();}
 void Wake(){
  if(rendering||!IsLoaded)return;
  last=clock.Elapsed.TotalSeconds;rendering=true;
  CompositionTarget.Rendering+=Frame;
 }
 void Stop(){CompositionTarget.Rendering-=Frame;rendering=false;}
 void Frame(object? sender,EventArgs args){
  double now=clock.Elapsed.TotalSeconds;
  var d=Mouse.GetPosition(this)-new Point(ActualWidth/2,83);
  hover.Step(IsMouseOver?(App.Store.Config.HoverScale-1)*Math.Exp(-d.LengthSquared/5400):0,now-last);
  last=now;InvalidateVisual();
  double duration=App.Store.Config.IconClickFeedback=="bounce"?IconEffects.BounceDuration:.19;
  if(!hover.Moving&&now-began>=duration)Stop();
 }
 protected override void OnRender(DrawingContext dc){
  dc.DrawRoundedRectangle(backdrop,IsKeyboardFocused?new Pen(Brushes.DodgerBlue,2):null,new Rect(RenderSize),15,15);
  double elapsed=clock.Elapsed.TotalSeconds-began;
  double size=52*(1+hover.Value);
  double lift=App.Store.Config.IconClickFeedback=="bounce"?52*.55*IconEffects.Bounce(elapsed):0;
  if(App.Store.Config.IconClickFeedback!="bounce"&&elapsed>=0&&elapsed<.19)size*=1-.06*Math.Sin(Math.PI*elapsed/.19);
  var rest=new Rect((ActualWidth-size)/2,111-size,size,size);
  if(App.Store.Config.IconDisplayEffect=="reflection")reflection.Draw(dc,rest,lift);
  rest.Y-=lift;dc.DrawImage(icon,rest);
 }
}
