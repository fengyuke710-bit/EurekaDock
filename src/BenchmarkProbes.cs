using System;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace EurekaDock;

// Reproducible inputs, no dependence on the current player, audio device or files.
internal static class BenchmarkProbes {
 static void Pump(int ms) {
  var frame=new DispatcherFrame();
  var timer=new DispatcherTimer {Interval=TimeSpan.FromMilliseconds(ms)};
  timer.Tick+=(_,_)=>{timer.Stop();frame.Continue=false;};
  timer.Start();
  Dispatcher.PushFrame(frame);
 }
 static object Measure(Action work) {
  using var process=Process.GetCurrentProcess();
  var cpu=process.TotalProcessorTime;
  long bytes=GC.GetTotalAllocatedBytes(true);
  var watch=Stopwatch.StartNew();
  work();
  watch.Stop();
  return new {Ms=watch.Elapsed.TotalMilliseconds, CpuMs=(process.TotalProcessorTime-cpu).TotalMilliseconds,
   AllocatedMB=(GC.GetTotalAllocatedBytes(true)-bytes)/1048576d};
 }
 internal static void Run(Store store) {
  store.Load();
  var c=store.Config;
  c.MusicColorMode="solid";
  c.MusicEnabled=false;
  var image=new byte[96*96*4];
  new Random(7).NextBytes(image);
  for(int i=3;i<image.Length;i+=4)image[i]=255;
  var icon=BitmapSource.Create(96,96,96,96,PixelFormats.Bgra32,null,image,384);
  icon.Freeze();
  void Bake(){var fog=new FogIcon(icon,3);_ = fog.Reflection;}
  for(int i=0;i<5;i++)Bake();
  var icons=Measure(()=>{for(int i=0;i<48;i++)Bake();});
  var fogFrame=new FogFrame(new FogIcon(icon,3));
  var group=new DrawingGroup();
  void DrawEdge(){using var dc=group.Open();fogFrame.Draw(dc,new Rect(12,0,64,64),1280,90);}
  DrawEdge();
  var stillEdge=Measure(()=>{for(int i=0;i<1500;i++)DrawEdge();});
  var window=new Window{Width=770,Height=118,ShowInTaskbar=false,ShowActivated=false,WindowStyle=WindowStyle.None,
   AllowsTransparency=true,Background=Brushes.Transparent,Left=0,Top=0};
  var bars=new MusicBars();
  window.Content=bars;window.Show();
  var track=new TrackInfo("Sample","Artist",icon,true);
  bars.SetTrack(track);Pump(1400);
  var record=Measure(()=>Pump(2200));
  bars.SetTrack(track with { Playing=false });Pump(950);
  var paused=Measure(()=>Pump(1800));
  bool pausedAnimating=bars.Animating;
  bars.Stop();
  var line=new MusicLine();
  window.Content=line;
  var spectrum=new float[48];
  int step=0;
  var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(16)};
  timer.Tick+=(_,_)=>{
   step++;
   for(int i=0;i<spectrum.Length;i++)spectrum[i]=(float)(.014+.009*Math.Sin(i*.33+step*.22));
   line.Feed(spectrum);
  };
  timer.Start();Pump(300);
  var lineSolid=Measure(()=>Pump(2200));
  c.MusicColorMode="custom";line.Refresh();Pump(300);
  var lineGradient=Measure(()=>Pump(2200));
  timer.Stop();line.Stop();window.Close();
  File.WriteAllText(Path.Combine(store.Root,"benchmark-results.json"), JsonSerializer.Serialize(
   new { icons, stillEdge, record, paused, pausedAnimating, lineSolid, lineGradient, step },
   new JsonSerializerOptions{WriteIndented=true}));
 }
}
