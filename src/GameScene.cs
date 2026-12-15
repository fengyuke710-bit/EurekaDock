using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace EurekaDock;

internal static class GameScene {
 const int ExclusiveDirect3D=3;
 const uint QueryLimitedInformation=0x1000;
 static readonly string[] GameFolders={
  @"\steamapps\common\", @"\gog games\", @"\xboxgames\"
 };
 static readonly string[] Separators={",","，",";","；","\r","\n"};

 [DllImport("shell32.dll")] static extern int SHQueryUserNotificationState(out int state);
 [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window,out uint process);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr window,StringBuilder name,int count);
 [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint access,bool inherit,uint process);
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern bool QueryFullProcessImageName(IntPtr process,int flags,StringBuilder path,ref int length);
 [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);

 static IntPtr lastWindow;
 static uint lastProcess;
 static string lastRules="";
 static long expires;
 static bool lastMatch;

 internal static bool IsActive(){
  IntPtr foreground=Native.GetForegroundWindow();
  bool exclusive=SHQueryUserNotificationState(out int state)>=0&&state==ExclusiveDirect3D;
  if(foreground==IntPtr.Zero)return false;
  GetWindowThreadProcessId(foreground,out uint process);
  if(process==0||process==(uint)Environment.ProcessId)return false;
  if(exclusive)return true;
  string rules=App.Store.Config.GameExecutables;
  long now=Environment.TickCount64;
  if(lastWindow==foreground&&lastProcess==process&&lastRules==rules&&now<expires)return lastMatch;
  lastWindow=foreground;lastProcess=process;lastRules=rules;expires=now+5000;
  return lastMatch=IsGameWindow(foreground);
 }

 internal static bool IsGameWindow(IntPtr window,bool exclusive=false){
  if(window==IntPtr.Zero)return false;
  GetWindowThreadProcessId(window,out uint process);
  if(process==0||process==(uint)Environment.ProcessId)return false;
  if(exclusive)return true;
  var className=new StringBuilder(128);
  GetClassName(window,className,className.Capacity);
  return MatchesGame(ReadExecutable(process),className.ToString(),App.Store.Config.GameExecutables);
 }

 internal static bool MatchesGame(string executable,string windowClass,string configuredGames){
  var name=Path.GetFileName(executable);
  foreach(var entry in configuredGames.Split(Separators,StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries)){
   if(entry.Equals(name,StringComparison.OrdinalIgnoreCase))return true;
  }
  // The editor and player can share an engine window class.
  if(name.Equals("Unity.exe",StringComparison.OrdinalIgnoreCase)||
     name.StartsWith("UnrealEditor",StringComparison.OrdinalIgnoreCase))return false;
  if(windowClass is "UnityWndClass" or "UnrealWindow")return true;
  foreach(string folder in GameFolders){
   if(executable.Contains(folder,StringComparison.OrdinalIgnoreCase))return true;
  }
  return false;
 }

 static string ReadExecutable(uint process){
  IntPtr handle=OpenProcess(QueryLimitedInformation,false,process);
  if(handle==IntPtr.Zero)return "";
  try{
   var path=new StringBuilder(1024);
   int length=path.Capacity;
   return QueryFullProcessImageName(handle,0,path,ref length)?path.ToString():"";
  }finally{CloseHandle(handle);}
 }
}
