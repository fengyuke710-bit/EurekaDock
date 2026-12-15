using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
namespace EurekaDock;
internal sealed class MusicAudio:IDisposable {
 [DllImport("EurekaDock.Native.dll")] static extern int MusicOpen(out IntPtr handle);
 [DllImport("EurekaDock.Native.dll")] static extern int MusicReadSpectrum(IntPtr handle,[Out] float[] bands);
 [DllImport("EurekaDock.Native.dll")] static extern int MusicOutputMuted(IntPtr handle);
 [DllImport("EurekaDock.Native.dll")] static extern void MusicClose(IntPtr handle);
 readonly ManualResetEvent stop=new(false);
 readonly Thread thread;
 readonly Action<float[]> consume;
 int disposed;
 internal const string MutedStatus="已连接，系统已静音";
 internal static string Status {get;private set;}="已关闭";
 internal static event Action? StatusChanged;
 static void SetStatus(string text){
  if(Status==text)return;
  Status=text;StatusChanged?.Invoke();
 }
 internal MusicAudio(Action<float[]> consumer){
  consume=consumer;
  thread=new Thread(Run){IsBackground=true,Name="EurekaDock system audio"};
  thread.Start();
 }
 void Run(){
  IntPtr handle=IntPtr.Zero;
  int previousError=0,quietSamples=0;
  var bands=new float[48];var sent=new float[48];
  long nextStatus=0;
  bool failed=false;
  try{
   while(!stop.WaitOne(0)){
    if(handle==IntPtr.Zero){
     int result=MusicOpen(out handle);
     if(result<0){
      SetStatus("等待可用播放设备（"+result.ToString("X8")+"）");
      if(previousError!=result){App.Store.Log("Music loopback: 0x"+result.ToString("X8"));previousError=result;}
      consume(new float[48]);
      if(stop.WaitOne(1500))break;
      continue;
     }
     previousError=0;nextStatus=0;quietSamples=0;
    }
    int hr=MusicReadSpectrum(handle,bands);
    if(hr<0){
     MusicClose(handle);handle=IntPtr.Zero;consume(new float[48]);Array.Clear(sent);
     if(stop.WaitOne(500))break;
     continue;
    }
    if(Environment.TickCount64>=nextStatus){
     SetStatus(MusicOutputMuted(handle)==1?MutedStatus:"已连接系统默认播放设备");
     nextStatus=Environment.TickCount64+900;
    }
    bool changed=false,quiet=true;
    for(int i=0;i<48;i++){
     changed|=Math.Abs(bands[i]-sent[i])>.00001f;
     quiet&=bands[i]<.00015f;
    }
    if(changed){consume((float[])bands.Clone());Array.Copy(bands,sent,48);}
    quietSamples=quiet?Math.Min(30,quietSamples+1):0;
    // Stay inside the 100 ms capture buffer even while the device is silent.
    if(stop.WaitOne(quietSamples>=30?36:16))break;
   }
  }catch(Exception ex){
   failed=true;App.Store.Log("Music capture: "+ex);consume(new float[48]);
  }finally{
   if(handle!=IntPtr.Zero)MusicClose(handle);
   SetStatus(failed?"音频采集暂不可用，请重新开启":"已关闭");
  }
 }
 public void Dispose(){
  if(Interlocked.Exchange(ref disposed,1)!=0)return;
  stop.Set();if(thread.Join(1500))stop.Dispose();
 }
}
internal sealed class MusicWindow:Window {
 readonly DockWindow dock;internal readonly MusicLine Line=new();internal readonly MusicBars Bars=new();readonly DispatcherTimer fullscreenTimer=new(){Interval=TimeSpan.FromMilliseconds(700)};MusicAudio? audio;MediaInfoReader? media;bool disposed,revealAudio,restorePausedTrack;
 internal Func<bool> FullscreenCheck=GameScene.IsActive;
 internal bool FullscreenPaused {get;private set;}
 internal bool WorkersRunning=>audio!=null||media!=null;
 internal bool CaptureRunning=>audio!=null;
 internal bool MetadataRunning=>media!=null;
 internal bool TrackInfoHidden=>Bars.TrackInfoHidden;
 internal void PrimeRevealTrack(TrackInfo value,bool hidden){
  if(disposed||!dock.Revealing||App.Store.Config.MusicStyle!="bars")return;
  // Validate the session again: a player may have closed while covered. A
  // confirmed paused session can restore a cover shown before suspension.
  restorePausedTrack=!hidden&&value.Available;
  Bars.SetStaticTrack(TrackInfo.Empty,true);
 }
 internal void BeginRevealAudio(){
  if(disposed||!dock.Revealing||!IsVisible||!App.Store.Config.MusicEnabled)return;
  revealAudio=true;
  if(App.Store.Config.MusicStyle=="bars")Bars.Refresh();else Line.Refresh();
  if(App.Store.Config.MusicStyle=="bars")StartMedia();
  StartAudio();
 }
 public MusicWindow(DockWindow owner){dock=owner;Owner=owner;Content=Line;WindowStyle=WindowStyle.None;AllowsTransparency=true;Background=null;ShowInTaskbar=false;ShowActivated=false;ResizeMode=ResizeMode.NoResize;IsHitTestVisible=false;Topmost=false;
  SourceInitialized+=(s,e)=>{var h=new WindowInteropHelper(this).Handle;Native.SetWindowLongPtr(h,-20,new IntPtr(Native.GetWindowLongPtr(h,-20).ToInt64()|0x08000000L|0x80L|0x20L));};
  fullscreenTimer.Tick+=(s,e)=>{if(IsVisible&&App.Store.Config.MusicEnabled){bool pause=App.Store.Config.SuspendWhenCovered&&FullscreenCheck();if(pause!=FullscreenPaused)Sync(true);}};
  Closed+=(s,e)=>{disposed=true;fullscreenTimer.Stop();audio?.Dispose();audio=null;media?.Dispose();media=null;Line.Stop();Bars.Stop();};
 }
 internal void Sync(bool visible){if(disposed)return;var c=App.Store.Config;
  if(!visible||!c.MusicEnabled){revealAudio=false;fullscreenTimer.Stop();FullscreenPaused=false;audio?.Dispose();audio=null;media?.Dispose();media=null;Line.Stop();Bars.Stop();Hide();return;}
  bool bars=c.MusicStyle=="bars";object view=bars?Bars:Line;if(Content!=view){Line.Stop();Bars.Stop();Content=view;}
  var dpi=VisualTreeHelper.GetDpi(dock);var screen=System.Windows.Forms.Screen.PrimaryScreen!.Bounds;double screenWidth=screen.Width/dpi.DpiScaleX,screenHeight=screen.Height/dpi.DpiScaleY;
  Width=Math.Clamp(screenWidth*c.WidthFraction*c.MusicLength+(bars?(Bars.CoverSize-Bars.BaseCoverSize)*1.5+14*(Bars.Scale-1):0),bars?Bars.CoverSize*1.5+100:32,screenWidth-8);Height=bars?Bars.CoverSize+12:c.MusicAmplitude*2.6+12;
  if(bars)Width+=2*Bars.HorizontalPadding;
  double baseline=bars?Height-6:Height-c.MusicAmplitude*.35-6;
  Left=screen.X/dpi.DpiScaleX+(screenWidth-Width)/2;Top=Math.Clamp(dock.MusicAnchorTop-c.MusicOffset-baseline,screen.Y/dpi.DpiScaleY,screen.Y/dpi.DpiScaleY+screenHeight-Height);
  if(dock.Revealing){
   Opacity=0;Show();fullscreenTimer.Stop();FullscreenPaused=false;
   if(!revealAudio){audio?.Dispose();audio=null;media?.Dispose();media=null;Line.Suspend();Bars.Suspend();}return;
  }
  revealAudio=false;
  Show();fullscreenTimer.Start();FullscreenPaused=c.SuspendWhenCovered&&FullscreenCheck();
  if(FullscreenPaused){audio?.Dispose();audio=null;media?.Dispose();media=null;Line.Suspend();Bars.Suspend();return;}
  if(bars){Bars.Refresh();StartMedia();}else{media?.Dispose();media=null;Line.Refresh();}
  StartAudio();
 }
 void StartAudio(){
  audio??=new MusicAudio(bands=>{if(!disposed)Dispatcher.BeginInvoke(()=>{if(audio!=null&&!disposed&&IsVisible){if(App.Store.Config.MusicStyle=="bars")Bars.Feed(bands);else Line.Feed(bands);}});});
 }
 void StartMedia(){
  media??=new MediaInfoReader(track=>{if(!disposed)Dispatcher.BeginInvoke(()=>{if(media!=null&&!disposed&&IsVisible&&App.Store.Config.MusicStyle=="bars"){Bars.SetTrack(track,restorePausedTrack);restorePausedTrack=false;}});});
 }
}
internal sealed class MusicLine:FrameworkElement {
 readonly double[] target=new double[24],level=new double[24];readonly Stopwatch time=Stopwatch.StartNew();double last,phase;bool rendering;
 readonly TranslateTransform travel=new();
 readonly double[] halfWave=new double[197];
 Pen? glow,stroke;
 Brush? ink;
 internal bool Animating=>rendering;internal double Energy {get{double sum=0;foreach(double x in level)sum+=x;return sum;}}
 internal double BandLevel(int index)=>level[index];
 internal void Feed(float[] incoming){
  // Rainmeter-style band envelopes: absolute level, short attack/decay, no peak
  // selection, normalization or layered moving lobes to hold the line up.
  bool changed=false;
  for(int i=0;i<24;i++){
   double power=(incoming[i*2]*incoming[i*2]+incoming[i*2+1]*incoming[i*2+1])*.5;
   double magnitude=Math.Max(0,Math.Sqrt(power)-.00035);
   double position=i/23.0,balance=Math.Clamp(position/.65,0,1),frequencyGain=1+.48*position*position*(3-2*position)+.12*balance*balance*(3-2*balance);
   double next=VolumeResponse(magnitude*frequencyGain,App.Store.Config.MusicSensitivity);
   changed|=Math.Abs(next-target[i])>.0001;target[i]=next;
  }
  if(changed||Energy>.001)Wake();
 }
 // Convex gain through the usable range: quiet changes gently, louder changes faster.
 internal static double VolumeResponse(double magnitude,double sensitivity){double x=Math.Clamp(magnitude*sensitivity*4,0,1);return 2.05*(.14*x+.86*x*x);}
 internal double Baseline=>ActualHeight-App.Store.Config.MusicAmplitude*.35-6;
 double Curve(double x){
  double p=x*25-1;int i=(int)Math.Floor(p);double t=p-i;
  double V(int index)=>index<0||index>=24?0:level[index];
  // Uniform cubic B-spline: continuous first and second derivatives at joins.
  double u=1-t;
  return (V(i-1)*u*u*u+V(i)*(3*t*t*t-6*t*t+4)+V(i+1)*(-3*t*t*t+3*t*t+3*t+1)+V(i+2)*t*t*t)/6;
 }
 internal double SymmetricDisplacement(double distance){
  double d=Math.Clamp(Math.Abs(distance),0,1),source=.05+.95*d;
  double local=Math.Max(Math.Max(level[0],level[1]*.95),Math.Max(level[2]*.8,level[3]*.55)),largest=0;foreach(double v in level)largest=Math.Max(largest,v);
  double g=Math.Clamp((local-.15)/.45,0,1);g=g*g*(3-2*g);
  double otherScale=largest>0?1-g*(1-Math.Min(1,local/largest)):1;
  double surrounding=(Curve(source)-.055*(Curve(source-.065)+Curve(source+.065)))*otherScale;
  // Gather nearby bands into a rounded central crest. Remove their broad
  // shoulder before adding the narrower crest, rather than blending two
  // similarly high shapes into a flat cap. Both kernels have zero axis slope.
  double centerWeight=Math.Exp(-d*d/(2*.075*.075)),centerPeak=local;
  double gatheredWeight=Math.Exp(-d*d/(2*.15*.15));
  double edge=Math.Clamp((1-d)/.08,0,1);edge=edge*edge*(3-2*edge);
  return (surrounding*(1-.55*gatheredWeight)*(1-centerWeight)+centerPeak*centerWeight)*edge;
 }
 internal double Displacement(double x)=>SymmetricDisplacement((x-.5)*2);
 internal void Refresh(){ink=null;InvalidateVisual();if(Energy>.001)Wake();}
 void Wake(){if(rendering)return;rendering=true;last=time.Elapsed.TotalSeconds;CompositionTarget.Rendering+=Frame;}
 void Frame(object? s,EventArgs e){double now=time.Elapsed.TotalSeconds,dt=Math.Clamp(now-last,0,.05);last=now;double attack=1-Math.Exp(-90*dt),release=1-Math.Exp(-26*dt);for(int i=0;i<24;i++){level[i]+=(target[i]-level[i])*(target[i]>level[i]?attack:release);if(Math.Abs(level[i])<.0001&&target[i]==0)level[i]=0;}phase=(phase+dt*1.5)%10;InvalidateVisual();if(Energy<.001&&Array.TrueForAll(target,x=>x==0)){Array.Clear(level);CompositionTarget.Rendering-=Frame;rendering=false;InvalidateVisual();}}
 internal void Stop(){CompositionTarget.Rendering-=Frame;rendering=false;Array.Clear(target);Array.Clear(level);InvalidateVisual();}
 internal void Suspend(){CompositionTarget.Rendering-=Frame;rendering=false;}
 void PrepareInk(){
  var c=App.Store.Config;
  if(c.MusicColorMode=="solid")ink=new SolidColorBrush(WaveColors.Parse(c.MusicColor));
  else{
   // Paint one seamless period, then translate it. Never allocate a fresh
   // palette, gradient stops or pens for an ordinary animation frame.
   var brush=new LinearGradientBrush{
    StartPoint=new Point(0,0),EndPoint=new Point(.5,0),
    SpreadMethod=GradientSpreadMethod.Repeat,RelativeTransform=travel
   };
   var palette=c.MusicColorMode=="custom"?c.MusicGradient.ConvertAll(WaveColors.Parse).ToArray():null;
   int samples=palette==null?24:palette.Length*12;
   for(int i=0;i<=samples;i++){
    double x=i/(double)samples;
    brush.GradientStops.Add(new GradientStop(WaveColors.Sample(c,x,palette),x));
   }
   ink=brush;
  }
  glow=new Pen(ink,6);
  stroke=new Pen(ink,1.8){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round,LineJoin=PenLineJoin.Round};
 }
 protected override void OnRender(DrawingContext dc){
  base.OnRender(dc);if(ActualWidth<2)return;
  double center=Baseline,amplitude=App.Store.Config.MusicAmplitude;
  if(ink==null)PrepareInk();
  if(ink is LinearGradientBrush)travel.X=phase*.05;
  ink!.Opacity=(150+Math.Min(1,Energy)*70)/255;
  // Both halves use the same displacement samples, including the center crest.
  int half=halfWave.Length-1;
  for(int i=0;i<=half;i++)halfWave[i]=center-amplitude*SymmetricDisplacement(i/(double)half);
  var geometry=new StreamGeometry();
  using(var g=geometry.Open()){
   g.BeginFigure(new Point(0,halfWave[half]),false,false);
   for(int i=1;i<=half*2;i++)g.LineTo(new Point(ActualWidth*i/(2*half),halfWave[Math.Abs(i-half)]),true,false);
  }
  geometry.Freeze();
  dc.PushOpacity(.13);dc.DrawGeometry(null,glow,geometry);dc.Pop();
  dc.DrawGeometry(null,stroke,geometry);
 }
}
