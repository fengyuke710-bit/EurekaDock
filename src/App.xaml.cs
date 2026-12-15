using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Threading;
using System.Windows;
using Forms = System.Windows.Forms;
namespace EurekaDock;
public partial class App : Application {
 internal static Store Store = null!;
 internal DockWindow Dock = null!;
 DesktopLifecycle? desktop;
 SettingsWindow? settings;
 Forms.NotifyIcon? tray;
 System.Drawing.Icon? trayIcon;
 Mutex? instance;
 bool ownsMutex,restarting;
 System.Windows.Threading.DispatcherTimer? startupWait;
 protected override void OnStartup(StartupEventArgs e) {
  base.OnStartup(e);
#if EUREKA_PROBES
  var marker=e.Args.FirstOrDefault(x=>x.StartsWith("--launch-marker="))?[16..];
  if(marker!=null) {File.WriteAllText(marker,"launch and arguments OK");Shutdown();return;}
#endif
  var data=e.Args.FirstOrDefault(x=>x.StartsWith("--data="))?[7..];
  Store=new Store(data??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"EurekaDock"));
#if EUREKA_PROBES
  if(DeveloperProbes.TryRun(this,e.Args,Store,data))return;
#endif
  DispatcherUnhandledException+=(s,a)=> { Store.Log("Unhandled UI: "+a.Exception); a.Handled=true; MessageBox.Show(a.Exception.Message,"EurekaDock"); };
  AppDomain.CurrentDomain.UnhandledException+=(s,a)=>Store.Log("Fatal: "+a.ExceptionObject);
  if(e.Args.Contains("--configure-startup")) {try{StartupRegistration.SetEnabled(true);Shutdown(0);}catch(Exception ex){Store.Log("Autostart setup failed: "+ex);Shutdown(1);}return;}
  instance=new Mutex(true,"Local\\EurekaDock",out ownsMutex);
  if(!ownsMutex) { if(e.Args.Contains("--settings"))Native.OpenExistingSettings(); Store.Log("Duplicate instance skipped; data="+Store.Root); Shutdown(); return; }
  Store.Log("Startup entry; mode="+(e.Args.Contains("--startup")?"login":"manual")+"; exe="+Environment.ProcessPath+"; data="+Store.Root);
  Store.Load();
  bool login=e.Args.Contains("--startup");
  if(login&&Native.DesktopHost()==IntPtr.Zero) {
   Store.Log("Login: waiting for Explorer desktop");int attempts=0;
   startupWait=new System.Windows.Threading.DispatcherTimer {Interval=TimeSpan.FromSeconds(1)};
   startupWait.Tick+=(s,a)=>{if(Native.DesktopHost()!=IntPtr.Zero||++attempts>=60){startupWait.Stop();StartDock(true);}};
   startupWait.Start();return;
  }
  StartDock(login);
 }
 void StartDock(bool login) {
  desktop=new DesktopLifecycle(this);desktop.Start();
  trayIcon=ProductIcon(32);
  tray=new Forms.NotifyIcon { Text="EurekaDock", Icon=trayIcon, Visible=true };
  var menu=new Forms.ContextMenuStrip();
  menu.Items.Add(L.T("打开设置"),null,(s,a)=>OpenSettings());
  var hide=new Forms.ToolStripMenuItem(L.T("暂时隐藏 Dock")) { CheckOnClick=true };
  hide.CheckedChanged+=(s,a)=>desktop.SetHidden(hide.Checked); menu.Items.Add(hide);
  menu.Items.Add(L.T("重启 EurekaDock"),null,(s,a)=>Restart());
  menu.Items.Add(L.T("退出"),null,(s,a)=>Shutdown());
  tray.ContextMenuStrip=menu; tray.DoubleClick+=(s,a)=>OpenSettings();
  Store.Log("Startup; rendering tier="+(System.Windows.Media.RenderCapability.Tier>>16));
  Store.Log("Configuration loaded; items="+Store.Config.Items.Count);
  if((Store.Config.Items.Count==0&&!login)||Environment.GetCommandLineArgs().Contains("--settings")) OpenSettings();
 }
 internal static System.Drawing.Icon ProductIcon(int size){
  // The PE already contains a multi-resolution icon. Share it with Settings and the tray.
  try{if(System.Drawing.Icon.ExtractIcon(Environment.ProcessPath!,0,size) is {} icon)return icon;}
  catch(Exception ex){Store.Log("Product icon: "+ex.Message);}
  return (System.Drawing.Icon)System.Drawing.SystemIcons.Application.Clone();
 }
 internal void OpenSettings() { if(settings==null) { settings=new SettingsWindow(); settings.Closed+=(s,a)=>{if(ReferenceEquals(MainWindow,settings))MainWindow=null;settings=null;}; } if(settings.WindowState==WindowState.Minimized)settings.WindowState=WindowState.Normal;settings.Show(); settings.Activate(); }
 internal void ReloadDock(){if(desktop!=null)desktop.Reload();else Dock?.Reload();}
 internal void RefreshTrayLanguage(){
  if(tray?.ContextMenuStrip is not {} menu)return;
  string[] labels={L.T("打开设置"),L.T("暂时隐藏 Dock"),L.T("重启 EurekaDock"),L.T("退出")};
  for(int i=0;i<labels.Length;i++)menu.Items[i].Text=labels[i];
 }
 internal void Restart(){restarting=true;Shutdown();}
 protected override void OnExit(ExitEventArgs e){
  startupWait?.Stop();desktop?.Dispose();Dock?.Close();
  var menu=tray?.ContextMenuStrip;tray?.Dispose();menu?.Dispose();trayIcon?.Dispose();
  Store?.Log("Exit");
  if(ownsMutex)instance?.ReleaseMutex();
  instance?.Dispose();
  // Restart after releasing the single-instance lock.
  if(restarting){
   try{
    var start=new ProcessStartInfo(StartupRegistration.LaunchTarget){UseShellExecute=true};
    start.ArgumentList.Add("--data="+Store!.Root);
    Process.Start(start);
   }catch(Exception ex){Store?.Log("Restart failed: "+ex);MessageBox.Show(ex.Message,"EurekaDock");}
  }
  base.OnExit(e);
 }
}
