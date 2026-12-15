using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace EurekaDock;
internal sealed partial class SettingsWindow {
 readonly DispatcherTimer saveDelay=new(){Interval=TimeSpan.FromMilliseconds(190)};
 readonly DispatcherTimer statusDelay=new(){Interval=TimeSpan.FromSeconds(3)};
 readonly Border statusBar=new(){Visibility=Visibility.Collapsed,Padding=new Thickness(22,7,22,7)};
 readonly Button undo=new(){Margin=new Thickness(10,0,0,0)};
 bool pendingSlider,previewQueued;
 static readonly string[] Symbols={"\uE713","\uE7F4","\uE8A9","\uE80A","\uE9D9","\uE8D6","\uE90F","\uE946","\uECAA"};
 DockPanel CreateSettingsShell(){
  var root=new DockPanel();
  var rail=new DockPanel {Width=210};
  rail.SetResourceReference(Panel.BackgroundProperty,"Rail");
  var brand=new StackPanel {Orientation=Orientation.Horizontal,Margin=new Thickness(21,24,8,25)};
  using(var icon=App.ProductIcon(48)){
   var source=Imaging.CreateBitmapSourceFromHIcon(icon.Handle,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());
   source.Freeze();
   var logo=new Image{Width=35,Height=35,Source=source};
   RenderOptions.SetBitmapScalingMode(logo,BitmapScalingMode.HighQuality);
   brand.Children.Add(logo);
  }
  brand.Children.Add(new TextBlock{Text="EurekaDock",FontSize=19,FontWeight=FontWeights.SemiBold,Margin=new Thickness(10,0,0,0),VerticalAlignment=VerticalAlignment.Center});
  DockPanel.SetDock(brand,Dock.Top);rail.Children.Add(brand);
  nav.BorderThickness=new Thickness(0);nav.FontSize=14;nav.Margin=new Thickness(11,0,11,12);
  nav.Background=Brushes.Transparent;nav.HorizontalContentAlignment=HorizontalAlignment.Stretch;
  ScrollViewer.SetHorizontalScrollBarVisibility(nav,ScrollBarVisibility.Disabled);
  ScrollViewer.SetCanContentScroll(nav,false);
  var names=PageNames();
  foreach(int index in new[]{0,1,8,2,3,4,5,6,7}){
   var item=new ListBoxItem {Content=NavLabel(index,names[index]),Tag=index,Style=(Style)FindResource("NavigationItem")};
   if(index==2||index==6)item.Margin=new Thickness(0,14,0,2);
   nav.Items.Add(item);
  }
  nav.SelectionChanged+=(_,_)=>{Render();pageScroll.ScrollToTop();};
  rail.Children.Add(nav);DockPanel.SetDock(rail,Dock.Left);root.Children.Add(rail);
  var footer=new DockPanel();
  undo.Click+=(_,_)=>UndoRemoval();
  DockPanel.SetDock(undo,Dock.Right);footer.Children.Add(undo);footer.Children.Add(status);statusBar.Child=footer;
  statusDelay.Tick+=(_,_)=>ClearStatus();
  DockPanel.SetDock(statusBar,Dock.Bottom);root.Children.Add(statusBar);
  return root;
 }
 static FrameworkElement NavLabel(int index,string label){
  var panel=new DockPanel();
  panel.Children.Add(new TextBlock{Text=Symbols[index],Width=28,FontFamily=new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"),FontSize=16,VerticalAlignment=VerticalAlignment.Center});
  panel.Children.Add(new TextBlock{Text=label,VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis});
  AutomationProperties.SetName(panel,label);
  return panel;
 }
 void ClearStatus(){statusDelay.Stop();statusBar.Visibility=Visibility.Collapsed;status.Text="";}
 void Say(string message,bool error=false,bool canUndo=false){
  statusDelay.Stop();status.Text=message;
  status.Foreground=(Brush)FindResource(error?"Error":"Secondary");
  statusBar.Background=(Brush)FindResource("Rail");statusBar.Visibility=Visibility.Visible;
  undo.ToolTip="Ctrl+Z";undo.Content=L.P("撤销移除","Undo removal");undo.Visibility=canUndo?Visibility.Visible:Visibility.Collapsed;
  if(!error&&!canUndo)statusDelay.Start();
 }
 static Grid ChoiceRow(string title,ComboBox choice){
  var grid=new Grid{Margin=new Thickness(0,0,0,8)};
  grid.ColumnDefinitions.Add(new ColumnDefinition());
  grid.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
  grid.Children.Add(new TextBlock{Text=title,TextWrapping=TextWrapping.Wrap,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,12,0)});
  choice.Margin=new Thickness(0);Grid.SetColumn(choice,1);grid.Children.Add(choice);
  AutomationProperties.SetName(choice,title);
  return grid;
 }
 void SectionLabel(string text){
  page.Children.Add(new Border{Height=1,Background=(Brush)FindResource("Stroke"),Margin=new Thickness(0,14,0,20)});
  page.Children.Add(new TextBlock{Text=text,FontSize=16,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,0,0,5)});
 }
 void FinishPage(){
  // One alignment axis for related controls, with fine dividers only between sliders.
  var rows=page.Children.OfType<Grid>().Where(g=>g.Tag is Slider).ToList();
  if(rows.Count>0){
   int slot=page.Children.IndexOf(rows[0]);
   var group=new StackPanel();
   foreach(var row in rows){
    page.Children.Remove(row);
    if(group.Children.Count>0)group.Children.Add(new Border{Height=1,Background=(Brush)FindResource("Stroke")});
    group.Children.Add(row);
   }
   page.Children.Insert(slot,new Border{CornerRadius=new CornerRadius(14),BorderThickness=new Thickness(1),
    BorderBrush=(Brush)FindResource("Stroke"),Margin=new Thickness(0,9,0,10),Padding=new Thickness(16,2,16,2),Child=group});
  }
  if(!SystemParameters.ClientAreaAnimation||!IsLoaded)return;
  var move=new TranslateTransform();page.RenderTransform=move;
  move.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(5,0,TimeSpan.FromMilliseconds(165)){
   EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop
  });
 }
 void Slider(string title,double value,double min,double max,Action<double> change,string format="0"){
  var row=new Grid{MinHeight=52,Margin=new Thickness(0,1,0,1)};
  row.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(4,GridUnitType.Star)});
  row.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(6,GridUnitType.Star)});
  row.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(71)});
  var label=new TextBlock{Text=title,TextWrapping=TextWrapping.Wrap,VerticalAlignment=VerticalAlignment.Center,FontSize=13,Margin=new Thickness(0,6,12,6)};
  var number=new TextBlock{Text=value.ToString(format,L.Culture),HorizontalAlignment=HorizontalAlignment.Center,FontWeight=FontWeights.SemiBold,
   FontSize=13,Foreground=(Brush)FindResource("Accent")};
  var chip=new Border{Child=number,CornerRadius=new CornerRadius(7),Background=(Brush)FindResource("Rail"),Padding=new Thickness(4,4,4,4),
   VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(10,0,0,0)};
  double step=format=="0" ? 1 : format=="0.0" ? .1 : .01;
  var slider=new Slider {Minimum=min,Maximum=max,Value=value,TickFrequency=step,SmallChange=step,LargeChange=Math.Max(step,(max-min)/10)};
  row.Tag=slider;AutomationProperties.SetName(slider,title);
  slider.ValueChanged+=(_,e)=>{
   number.Text=e.NewValue.ToString(format,L.Culture);change(e.NewValue);pendingSlider=true;
   if(!previewQueued&&SelectedPage is 1 or 5){
    previewQueued=true;
    Dispatcher.BeginInvoke(DispatcherPriority.Render,()=>{
     previewQueued=false;
     if(pendingSlider)((App)Application.Current).Dock?.PreviewLayout();
    });
   }
   saveDelay.Stop();saveDelay.Start();
  };
  slider.AddHandler(Thumb.DragCompletedEvent,new DragCompletedEventHandler((_,_)=>FlushSliders()),true);
  slider.LostKeyboardFocus+=(_,_)=>FlushSliders();
  Grid.SetColumn(slider,1);Grid.SetColumn(chip,2);
  row.Children.Add(label);row.Children.Add(slider);row.Children.Add(chip);page.Children.Add(row);
 }
 void FlushSliders(){if(pendingSlider)Save();}
}
