using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace EurekaDock;
internal sealed partial class SettingsWindow {
 TextBox? appSearch;
 TextBlock? appCount;
 sealed record Removal(Configuration Owner,DockItem Item,int Index,bool Quick);
 Removal? removed;
 void AddAppSearch(){
  var row=new DockPanel{Margin=new Thickness(0,9,0,0)};
  appCount=new TextBlock{VerticalAlignment=VerticalAlignment.Center,FontSize=13,
   Foreground=(Brush)FindResource("Secondary"),Margin=new Thickness(14,0,2,0)};
  DockPanel.SetDock(appCount,Dock.Right);row.Children.Add(appCount);
  var area=new Grid();
  string hint=L.P("搜索名称或路径    Ctrl+F","Search name or path    Ctrl+F");
  var search=appSearch=new TextBox{Name="AppSearch",Padding=new Thickness(31,6,32,6),ToolTip=hint};
  AutomationProperties.SetName(search,hint);
  area.Children.Add(search);
  area.Children.Add(new TextBlock{FontFamily=new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"),
   Text="\uE721",Margin=new Thickness(10,0,0,0),VerticalAlignment=VerticalAlignment.Center,
   IsHitTestVisible=false,Foreground=(Brush)FindResource("Secondary")});
  var empty=new TextBlock{Text=hint,FontSize=13,Margin=new Thickness(32,0,0,0),VerticalAlignment=VerticalAlignment.Center,
   IsHitTestVisible=false,Foreground=(Brush)FindResource("Secondary")};
  area.Children.Add(empty);
  var clear=new Button{Content="×",FontSize=16,Padding=new Thickness(0),Width=27,MinHeight=26,Height=26,Margin=new Thickness(0,0,4,0),
   HorizontalAlignment=HorizontalAlignment.Right,Background=Brushes.Transparent,BorderThickness=new Thickness(0),Visibility=Visibility.Collapsed};
  AutomationProperties.SetName(clear,L.P("清空搜索","Clear search"));
  clear.Click+=(_,_)=>{search.Clear();search.Focus();};
  search.TextChanged+=(_,_)=>{
   empty.Visibility=search.Text.Length==0?Visibility.Visible:Visibility.Collapsed;
   clear.Visibility=search.Text.Length==0?Visibility.Collapsed:Visibility.Visible;
   RefreshApps();
  };
  area.Children.Add(clear);row.Children.Add(area);page.Children.Add(row);
 }
 void RefreshApps(){
  if(apps==null)return;
  (apps as AppReorderList)?.Cancel();
  var selected=apps.SelectedItem as DockItem;
  string query=appSearch?.Text.Trim()??"";
  var matches=query.Length==0?C.Items.ToList():C.Items.Where(i=>
   i.Name.Contains(query,StringComparison.CurrentCultureIgnoreCase)||
   i.Target.Contains(query,StringComparison.OrdinalIgnoreCase)).ToList();
  // Rebind even when the same objects remain: visibility and display names may
  // have changed in place, and selection-dependent actions need a fresh state.
  apps.ItemsSource=null;apps.ItemsSource=matches;
  if(selected!=null&&matches.Contains(selected)){apps.SelectedItem=selected;apps.ScrollIntoView(selected);}
  if(appCount!=null)appCount.Text=query.Length==0?
   L.F("共 {0} 项 · 隐藏 {1} 项","{0} items · {1} hidden",matches.Count,matches.Count(i=>i.Hidden)):
   L.F("找到 {0} 项","{0} matches",matches.Count);
 }
 void ReorderApp(DockItem item,int index){
  if(apps==null)return;
  var visible=apps.Items.Cast<DockItem>().ToList();
  int from=visible.IndexOf(item);
  if(from<0||index<0||index>=visible.Count||index==from)return;
  // In filtered results only swap the slots that actually matched the query.
  var matched=new HashSet<DockItem>(visible);
  visible.RemoveAt(from);visible.Insert(index,item);
  int next=0;
  for(int i=0;i<C.Items.Count;i++)if(matched.Contains(C.Items[i]))C.Items[i]=visible[next++];
  Save();RefreshApps();apps.SelectedItem=item;apps.ScrollIntoView(item);
 }
 void RemoveItem(DockItem item,bool quick){
  var items=quick?C.QuickItems:C.Items;
  int index=items.IndexOf(item);
  int selection=apps?.SelectedIndex??0;
  if(index<0)return;
  items.RemoveAt(index);
  if(!Save()){items.Insert(index,item);return;}
  removed=new Removal(C,item,index,quick);
  if(quick)Render();else{
   RefreshApps();
   if(apps!=null&&apps.Items.Count>0)apps.SelectedIndex=Math.Clamp(selection,0,apps.Items.Count-1);
  }
  Say(L.F("已移除“{0}”，原文件保留。","Removed “{0}”. The original file is unchanged.",item.Name),canUndo:true);
 }
 void UndoRemoval(){
  if(removed is not {} entry||!ReferenceEquals(entry.Owner,C))return;
  var items=entry.Quick?C.QuickItems:C.Items;
  if(items.Count>=(entry.Quick?50:1000)||items.Any(x=>x.Id==entry.Item.Id)){
   Say(L.P("列表已满或已包含此项。","The list is full or already contains this item."),true);return;
  }
  items.Insert(Math.Min(entry.Index,items.Count),entry.Item);
  if(!Save()){items.Remove(entry.Item);return;}
  removed=null;
  if(entry.Quick)Render();else{
   RefreshApps();
   if(apps!=null&&apps.Items.Contains(entry.Item)){apps.SelectedItem=entry.Item;apps.ScrollIntoView(entry.Item);}
  }
  Say(L.F("已恢复“{0}”。","Restored “{0}”.",entry.Item.Name));
 }
 void SettingsKeyDown(object sender,KeyEventArgs e){
  bool ctrl=Keyboard.Modifiers==ModifierKeys.Control;
  if(SelectedPage==2&&appSearch!=null&&ctrl&&e.Key==Key.F){
   appSearch.Focus();appSearch.SelectAll();e.Handled=true;return;
  }
  if(e.Key==Key.Escape&&appSearch?.Text.Length>0){appSearch.Clear();e.Handled=true;return;}
  if(Keyboard.FocusedElement is TextBoxBase)return;
  if(ctrl&&e.Key==Key.Z&&removed is {} entry&&SelectedPage==(entry.Quick?3:2)){
   UndoRemoval();e.Handled=true;return;
  }
  if(apps?.SelectedItem is not DockItem item||!apps.IsKeyboardFocusWithin)return;
  if(e.Key==Key.F2){RenameDialog(item);e.Handled=true;}
  else if(ctrl&&e.Key is Key.Up or Key.Down){
   ReorderApp(item,apps.SelectedIndex+(e.Key==Key.Up?-1:1));e.Handled=true;
   (apps.ItemContainerGenerator.ContainerFromItem(item) as ListBoxItem)?.Focus();
  }
 }
}
