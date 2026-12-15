using System;
using System.IO;
using System.Linq;

namespace EurekaDock;

// Only included in explicitly requested QA builds. Never run a fixture on the user's settings.
internal static class DeveloperProbes {
 internal static bool TryRun(App app,string[] args,Store store,string? data){
  string? command=args.FirstOrDefault(a=>a=="--probe"||a=="--smoke"||a.EndsWith("-probe",StringComparison.Ordinal));
  if(command==null)return false;
  string user=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"EurekaDock");
  if(string.IsNullOrWhiteSpace(data)||Path.GetFullPath(Path.TrimEndingDirectorySeparator(data)).Equals(user,StringComparison.OrdinalIgnoreCase)){
   app.Shutdown(2);return true;
  }
  string name=command=="--probe"?"probe":command=="--smoke"?"smoke":command[2..^6];
  try{
   switch(name){
    case "game-window": FullscreenProbes.RunGameWindow(args.First(x=>x.StartsWith("--coverage-phase="))[17..]);return true;
    case "coverage-window": FullscreenProbes.RunCoverageWindow(args.First(x=>x.StartsWith("--coverage-phase="))[17..]);return true;
    case "smoke": Probes.Smoke(store);return true;
    case "visual": VisualProbes.Run(store);return true;
   }
   Action<Store> run=name switch {
    "probe"=>Probes.Run,
    "benchmark"=>BenchmarkProbes.Run,
    "polish"=>PolishProbes.Run,
    "performance"=>PerformanceProbes.Run,
    "game-scene"=>FullscreenProbes.RunGameScene,
    "fullscreen"=>FullscreenProbes.Run,
    "default-settings"=>DefaultSettingsProbes.Run,
    "audio-layout"=>AudioLayoutProbes.Run,
    "visibility"=>VisibilityProbes.Run,
    "language"=>LanguageProbes.Run,
    "barwave"=>BarWaveProbes.Run,
    "wavecolor"=>WaveColorProbes.Run,
    "music"=>MusicProbes.Run,
    "edge"=>EdgeProbes.Run,
    "quick"=>QuickProbes.Run,
    "list"=>ListProbes.Run,
    "usability"=>UsabilityProbes.Run,
    "startup"=>StartupProbes.Run,
    "accessory"=>AccessoryProbes.Run,
    "icon-effects"=>IconEffectsProbes.Run,
    _=>throw new ArgumentException("Unknown probe "+command)
   };
   run(store);
   app.Shutdown(0);
  }catch(Exception ex){
   File.WriteAllText(Path.Combine(store.Root,Path.GetFileName(name)+"-failure.txt"),ex.ToString());
   app.Shutdown(1);
  }
  return true;
 }
}
