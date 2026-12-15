using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
namespace EurekaDock;
internal sealed class QuickGrid:Canvas {
 const double Cell=92;
 readonly List<Border> cards=new();
 readonly List<DockItem> items;
 readonly int columns,capacity;
 Pen? emptyBorder;
 Pen MakeEmptyBorder(){
  var pen=new Pen(TryFindResource("Stroke") as Brush??Brushes.Gray,1){DashStyle=new DashStyle(new[]{4d,4d},0)};
  pen.Freeze();return pen;
 }
 protected override void OnRender(DrawingContext dc){
  base.OnRender(dc);
  for(int i=items.Count;i<capacity;i++){
   var p=Position(i);
   dc.DrawRoundedRectangle(null,emptyBorder??=MakeEmptyBorder(),new Rect(p.X+1,p.Y+1,Cell-8,Cell-8),10,10);
  }
 }
 int from=-1,to=-1;Point down;bool dragging,settling;
 readonly System.Windows.Threading.DispatcherTimer autoScroll=new(){Interval=TimeSpan.FromMilliseconds(16)};
 internal DockItem? Selected {get;private set;}
 internal event Action? Changed;
 internal event Action? SelectionChanged;
 internal int TargetIndex=>to;
 public QuickGrid(List<DockItem> source,int cols,int capacity){
  items=source;columns=cols;this.capacity=capacity;HorizontalAlignment=HorizontalAlignment.Left;VerticalAlignment=VerticalAlignment.Top;Width=columns*Cell;Height=Math.Max(Cell,Math.Ceiling(Math.Max(capacity,items.Count)/(double)columns)*Cell);Background=Brushes.Transparent;Focusable=true;
  int visibleIndex=0;
  for(int i=0;i<items.Count;i++){
   int index=i;var item=items[i];var panel=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
   bool overflow=!item.Hidden&&visibleIndex++>=capacity;
   panel.Children.Add(new Image{Source=Native.Icon(item,64),Width=44,Height=44,Margin=new Thickness(0,0,0,4)});
   panel.Children.Add(new TextBlock{Text=item.Name,TextAlignment=TextAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis,FontSize=11});
   if(item.Hidden)panel.Children.Add(new TextBlock{Text=L.P("已隐藏","Hidden"),TextAlignment=TextAlignment.Center,FontSize=10,Opacity=.85});
   var card=new Border{Width=Cell-6,Height=Cell-6,CornerRadius=new CornerRadius(10),Child=panel,Padding=new Thickness(5),ToolTip=item.ToString()+(overflow?L.T(" · 超出当前容量，扩大行列后显示"):""),Opacity=(item.Hidden||overflow)?0.5:1,RenderTransform=new TranslateTransform()};
   card.SetResourceReference(Border.BackgroundProperty,"Control");
   var p=Position(i);SetLeft(card,p.X);SetTop(card,p.Y);cards.Add(card);Children.Add(card);
   card.MouseLeftButtonDown+=(s,e)=>{if(settling)return;Begin(index,e.GetPosition(this));CaptureMouse();Focus();e.Handled=true;};
  }
  autoScroll.Tick+=(s,e)=>{if(from<0||settling||!IsMouseCaptured)return;DependencyObject? parent=VisualTreeHelper.GetParent(this);while(parent!=null&&parent is not ScrollViewer)parent=VisualTreeHelper.GetParent(parent);if(parent is ScrollViewer scroll){double y=Mouse.GetPosition(scroll).Y;double speed=y<30?-8:y>scroll.ActualHeight-30?8:0;if(speed!=0){scroll.ScrollToVerticalOffset(scroll.VerticalOffset+speed);MoveTo(Mouse.GetPosition(this));}}};
  MouseMove+=(s,e)=>{if(from<0||settling||e.LeftButton!=MouseButtonState.Pressed)return;MoveTo(e.GetPosition(this));};
  MouseLeftButtonUp+=(s,e)=>Finish();
  LostMouseCapture+=(s,e)=>{if(!settling)Cancel();};
  KeyDown+=(s,e)=>{if(e.Key==Key.Escape){Cancel();e.Handled=true;}};
  Unloaded+=(s,e)=>Cancel();
 }
 Point Position(int index)=>new Point(index%columns*Cell,index/columns*Cell);
 internal void SelectItem(DockItem? item){
  int index=item==null?-1:items.IndexOf(item);
  Selected=index<0?null:item;
  for(int i=0;i<cards.Count;i++){
   cards[i].BorderBrush=Brushes.SteelBlue;cards[i].BorderThickness=new Thickness(i==index?1:0);
  }
  SelectionChanged?.Invoke();
 }
 internal void Begin(int index,Point pointer){Cancel();from=to=index;down=pointer;SelectItem(items[index]);SetZIndex(cards[index],10);autoScroll.Start();}
 internal void MoveTo(Point pointer){if(from<0||settling)return;var delta=pointer-down;if(!dragging&&delta.Length<5)return;dragging=true;
  var t=(TranslateTransform)cards[from].RenderTransform;t.X=delta.X;t.Y=delta.Y;
  var center=Position(from)+delta+new Vector(Cell/2,Cell/2);
  int col=Math.Clamp((int)Math.Floor(center.X/Cell),0,columns-1),row=Math.Max(0,(int)Math.Floor(center.Y/Cell));
  int next=Math.Clamp(row*columns+col,0,items.Count-1);if(next==to)return;
  int previous=to;to=next;
  for(int i=Math.Min(previous,to);i<=Math.Max(previous,to);i++)if(i!=from){int target=to>from&&i>from&&i<=to?i-1:to<from&&i>=to&&i<from?i+1:i;var offset=Position(target)-Position(i);Animate(cards[i],offset);}
 }
 static void Animate(Border card,Vector offset,Action? done=null){var t=(TranslateTransform)card.RenderTransform;
  void Axis(DependencyProperty property,double value,Action? complete){double old=(double)t.GetValue(property);if(complete==null&&(double)t.GetAnimationBaseValue(property)==value)return;t.BeginAnimation(property,null);t.SetValue(property,value);var a=new DoubleAnimation(old,value,TimeSpan.FromMilliseconds(220)){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut}};if(complete!=null)a.Completed+=(s,e)=>complete();t.BeginAnimation(property,a);}
  Axis(TranslateTransform.XProperty,offset.X,null);Axis(TranslateTransform.YProperty,offset.Y,done);
 }
 internal void Finish(){autoScroll.Stop();if(from<0||settling)return;if(!dragging){Cancel();return;}settling=true;ReleaseMouseCapture();int source=from,target=to;
  Animate(cards[source],Position(target)-Position(source),()=>{if(from!=source)return;var item=items[source];items.RemoveAt(source);items.Insert(target,item);Cancel();Changed?.Invoke();});
 }
 internal void Cancel(){autoScroll.Stop();from=to=-1;dragging=settling=false;if(IsMouseCaptured)ReleaseMouseCapture();int selected=Selected==null?-1:items.IndexOf(Selected);for(int i=0;i<cards.Count;i++){var card=cards[i];var t=(TranslateTransform)card.RenderTransform;t.BeginAnimation(TranslateTransform.XProperty,null);t.BeginAnimation(TranslateTransform.YProperty,null);t.X=t.Y=0;SetZIndex(card,0);card.BorderThickness=new Thickness(selected==i?1:0);}}
}
