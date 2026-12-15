using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;

namespace EurekaDock;
internal static class PolishProbes {
 static void Pump(int ms){
  var frame=new DispatcherFrame();
  var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(ms)};
  timer.Tick+=(_,_)=>{timer.Stop();frame.Continue=false;};
  timer.Start();Dispatcher.PushFrame(frame);
 }
 static IEnumerable<T> Find<T>(DependencyObject root) where T:DependencyObject{
  if(root is T match)yield return match;
  for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++)
   foreach(var item in Find<T>(VisualTreeHelper.GetChild(root,i)))yield return item;
 }
 internal static void Run(Store store){
  var checks=new List<string>();
  void Check(bool ok,string message){if(!ok)throw new InvalidOperationException(message);checks.Add("PASS "+message);}
  foreach(var (spring,drag) in new[]{(100d,20d),(200d,10d),(40d,35d)}){
   var positions=new List<double>();
   foreach(int hz in new[]{60,144,240}){
    var motion=new Carousel();motion.Wheel(4);
    for(int i=0;i<hz/6;i++)motion.Step(1d/hz,spring,drag);
    motion.Wheel(-6);
    for(int i=0;i<hz/6;i++)motion.Step(1d/hz,spring,drag);
    positions.Add(motion.Position);
    for(int i=0;i<hz*12;i++)motion.Step(1d/hz,spring,drag);
    Check(!motion.Moving&&motion.Position==-2,$"exact stop {spring}/{drag} at {hz}Hz");
   }
   Check(positions.Max()-positions.Min()<1e-10,$"same reversal trajectory {spring}/{drag}");
  }
  store.Load();
  var c=store.Config;c.Language="en";c.MusicEnabled=false;
  var a=new DockItem{Name="Found Alpha",Target=Environment.ProcessPath!,Arguments="--example"};
  var b=new DockItem{Name="Keep",Target=store.Root,Hidden=true};
  var d=new DockItem{Name="Found Delta",Target=store.Root};
  c.Items.AddRange(new[]{a,b,d});
  for(int i=0;i<397;i++)c.Items.Add(new DockItem{Name="Sample "+i,Target=store.Root});
  c.QuickItems.Add(new DockItem{Name="Quick",Target=Environment.ProcessPath!});store.Save();
  int writes=0;store.Changed+=()=>writes++;
  var app=(App)Application.Current;
  using var desktop=new DesktopLifecycle(app){Covered=()=>false};desktop.Start();
  var settings=new SettingsWindow();settings.Show();Pump(130);
  void Button(string label){
   var button=Find<Button>(settings).Single(x=>x.Content?.ToString()==label);
   Check(button.IsEnabled&&button.IsVisible,"accessible action "+label);
   button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));Pump(100);
  }
  var languages=Find<ComboBox>(settings).Single();languages.IsDropDownOpen=true;Pump(120);
  Check(languages.IsDropDownOpen&&languages.ItemContainerGenerator.ContainerFromIndex(1) is ComboBoxItem {IsVisible:true},"language popup is usable");
  languages.IsDropDownOpen=false;
  settings.SelectPage(1);Pump(180);
  var size=Find<Slider>(settings).First();
  int before=writes;
  for(int i=0;i<80;i++)size.Value=41+i*.25;
  Check(writes==before&&Math.Abs(c.IconSize-60.75)<.001,"80 slider changes preview without 80 disk writes");
  Pump(350);
  Check(writes==before+1,"one save after the gesture");
  Check(store.Verify().Length>0,"both configuration files validate");
  size.Value=57;settings.SelectPage(2);Pump(160);
  Check(writes==before+2&&JsonSerializer.Deserialize<Configuration>(File.ReadAllText(Path.Combine(store.Root,"config.json")))!.IconSize==57,"switching page flushes pending edits");
  var list=Find<AppReorderList>(settings).Single();
  int rows=Find<ListBoxItem>(list).Count();
  Check(rows>5&&rows<80,"viewport virtualization: "+rows+" realized rows of 400");
  var query=Find<TextBox>(settings).Single(t=>t.Name=="AppSearch");
  query.Text="fOuNd";Pump(130);
  Check(list.Items.Count==2,"case-insensitive search");
  list.Begin(a);list.UpdateOffset(34);list.Finish();Pump(380);
  Check(c.Items[0]==d&&c.Items[1]==b&&c.Items[2]==a&&b.Hidden,"filtered reorder preserves unmatched slots");
  list.SelectedItem=a;Button("Remove from Dock");
  Check(!c.Items.Contains(a)&&File.Exists(a.Target),"remove is list-only");
  Button("Undo removal");
  Check(c.Items[2]==a&&c.Items[2].Arguments=="--example","undo restores identity, order and arguments");
  query.Text=Path.GetFileName(Environment.ProcessPath!);Pump(120);
  Check(list.Items.Count==1&&list.Items[0]==a,"path search");
  query.Clear();Pump(150);
  list.ScrollIntoView(c.Items[^1]);Pump(200);
  Check(list.ItemContainerGenerator.ContainerFromIndex(399)!=null,"last row accessible with virtualization");
  settings.SelectPage(3);Pump(150);
  var grid=Find<QuickGrid>(settings).Single();var item=c.QuickItems[0];grid.SelectItem(item);
  Button("Remove from panel");Check(c.QuickItems.Count==0,"independent panel removal");
  Button("Undo removal");Check(c.QuickItems.Count==1&&c.QuickItems[0]==item,"undo restores panel item");
  settings.SelectPage(8);Pump(160);
  var preview=Find<IconPreview>(settings).Single();
  c.IconClickFeedback="bounce";c.IconDisplayEffect="reflection";
  preview.Play();Pump(140);Check(preview.Animating,"icon preview can run without launching");
  settings.SelectPage(4);Pump(100);
  Check(!preview.Animating,"leaving the preview detaches animation callbacks");
  var springControl=Find<Slider>(settings).First();
  springControl.Value=131;settings.Close();Pump(80);
  var reader=new Store(store.Root);reader.Load();
  Check(reader.Config.Spring==131&&reader.Config.Items.Count==400&&reader.Config.QuickItems.Count==1,"close flushes and retains both lists");
  Check(!File.ReadAllText(Path.Combine(store.Root,"config.json")).Contains("\"Available\""),"file availability is computed only at runtime");
  var bars=new MusicBars();var host=new Window{Content=bars,Width=620,Height=120,ShowInTaskbar=false,ShowActivated=false};host.Show();
  var song=new TrackInfo("Song","Artist",null,true);
  bars.SetTrack(song);Pump(1400);double angle=bars.Angle;
  bars.SetTrack(song with{Playing=false});Pump(1000);
  Check(!bars.Animating&&bars.Angle>angle&&!bars.TrackInfoHidden&&bars.TrackReveal==1,"record coasts to rest while paused details stay visible");
  double paused=bars.Angle;Pump(160);Check(bars.Angle==paused,"no invisible rotation while paused");
  bars.SetTrack(song);Pump(190);Check(bars.Angle>paused&&bars.Animating,"playback restarts vinyl");
  bars.Stop();host.Close();
  File.WriteAllText(Path.Combine(store.Root,"polish-results.json"),JsonSerializer.Serialize(checks,new JsonSerializerOptions{WriteIndented=true}));
 }
}
