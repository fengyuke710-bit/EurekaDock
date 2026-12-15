using System;
using System.Windows;
using System.Windows.Interop;
namespace EurekaDock;
internal static class SettingsRendering {
 [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
 static extern int DwmSetWindowAttribute(IntPtr hwnd,int attribute,ref int value,int size);
 static void TitleBar(Window window){
  int dark=App.Store.Config.DarkMode?1:0;
  DwmSetWindowAttribute(new WindowInteropHelper(window).Handle,20,ref dark,sizeof(int));
 }
 static ResourceDictionary Palette()=>new(){
  Source=new Uri(App.Store.Config.DarkMode?"/EurekaDock;component/SettingsDark.xaml":"/EurekaDock;component/SettingsLight.xaml",UriKind.Relative)
 };
 internal static void Refresh(Window window){
  window.Resources.MergedDictionaries[0]=Palette();
  TitleBar(window);
 }
 internal static void Stabilize(Window window) {
  window.SourceInitialized+=(s,e)=> {
   TitleBar(window);
   var source=HwndSource.FromHwnd(new WindowInteropHelper(window).Handle);
   if(source?.CompositionTarget!=null)source.CompositionTarget.RenderMode=RenderMode.SoftwareOnly;
  };
  window.Resources.MergedDictionaries.Add(Palette());
  window.Resources.MergedDictionaries.Add(new ResourceDictionary{
   Source=new Uri("/EurekaDock;component/SettingsTheme.xaml",UriKind.Relative)
  });
  window.FontFamily=new System.Windows.Media.FontFamily("Segoe UI Variable Text, Microsoft YaHei UI, Segoe UI");
  window.FontSize=14;
  window.SetResourceReference(Window.ForegroundProperty,"Ink");
  window.SetResourceReference(Window.BackgroundProperty,"Surface");
  window.UseLayoutRounding=true;
  window.SnapsToDevicePixels=true;
 }
}
