# PowerShell 7. Reuse the local, complete Microsoft runtime from a trusted
# EurekaDock package. Never copy the old app, settings, logs or arbitrary files.
param(
 [Parameter(Mandatory)][string]$RuntimeArchive,
 [Parameter(Mandatory)][string]$Destination,
 [string]$Build=(Join-Path $PSScriptRoot '..\bin')
)
$ErrorActionPreference='Stop'
$source=(Resolve-Path -LiteralPath $RuntimeArchive).Path
$output=$ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Destination)
if(Test-Path -LiteralPath $output){throw 'Choose a new ZIP destination.'}
$files='EurekaDock.exe','EurekaDock.dll','EurekaDock.deps.json','EurekaDock.runtimeconfig.json','EurekaDock.Media.dll','EurekaDock.Native.dll'
$payload=[ordered]@{
 'EurekaDock.exe'=(Join-Path $Build 'EurekaDock.Launcher.exe')
 'README.txt'=(Join-Path $PSScriptRoot 'README.txt')
 'EurekaDock-LICENSE.txt'=(Join-Path $PSScriptRoot '..\LICENSE')
}
foreach($name in $files){$payload["app/$name"]=Join-Path $Build $name}
foreach($file in $payload.Values){if(!(Test-Path -PathType Leaf -LiteralPath $file)){throw "Missing $file"}}
$library=[Text.Encoding]::UTF8.GetString([IO.File]::ReadAllBytes($payload['app/EurekaDock.dll']))
if($library.Contains('DeveloperProbes')){throw 'Build the production binary before packaging.'}
$level=[IO.Compression.CompressionLevel]::SmallestSize
$original=[IO.Compression.ZipFile]::OpenRead($source)
try{
 $zip=[IO.Compression.ZipFile]::Open($output,[IO.Compression.ZipArchiveMode]::Create)
 try{
  foreach($entry in $original.Entries){
   $name=$entry.FullName
   if($name -notmatch '^(host/|shared/|dotnet\.exe$|LICENSE\.txt$|ThirdPartyNotices\.txt$|Start EurekaDock\.cmd$)'){continue}
   if($name -match '(^|/)\.\.(/|$)|\\|:|(^|/)(config(\.backup)?\.json|logs/)|\.(pdb|log)$'){throw "Unexpected runtime entry $name"}
   # Neutral English is embedded. Retain Simplified and Traditional Chinese.
   if($name -match '/(cs|de|es|fr|it|ja|ko|pl|pt-BR|ru|tr)/[^/]+\.resources\.dll$'){continue}
   $dest=$zip.CreateEntry($name,$level)
   $read=$entry.Open()
   try{$write=$dest.Open();try{$read.CopyTo($write)}finally{$write.Dispose()}}finally{$read.Dispose()}
  }
  foreach($key in $payload.Keys){[void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip,$payload[$key],$key,$level)}
 }finally{$zip.Dispose()}
}finally{$original.Dispose()}
$check=[IO.Compression.ZipFile]::OpenRead($output)
try{
 foreach($key in $payload.Keys){
  $entry=$check.GetEntry($key)
  if(!$entry){throw "Missing $key"}
  $stream=$entry.Open()
  try{$actual=[Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($stream))}finally{$stream.Dispose()}
  if($actual -ne (Get-FileHash -LiteralPath $payload[$key]).Hash){throw "Mismatch $key"}
 }
 foreach($required in 'host/fxr/[^/]+/hostfxr.dll','shared/Microsoft.NETCore.App/[^/]+/coreclr.dll','shared/Microsoft.WindowsDesktop.App/[^/]+/PresentationFramework.dll','LICENSE.txt','ThirdPartyNotices.txt'){
  if(!($check.Entries.FullName -match ('^'+$required+'$'))){throw "Missing runtime dependency $required"}
 }
 [pscustomobject]@{Files=$check.Entries.Count;Bytes=(Get-Item $output).Length;OriginalBytes=(Get-Item $source).Length;Archive=$output}
}finally{$check.Dispose()}
