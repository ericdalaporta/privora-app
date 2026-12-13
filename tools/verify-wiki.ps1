# Opt-in integration check. No Vision credential, user files or paid requests.
param([string]$Contact = $env:PRIVORA_NETPROBE_CONTACT)
$ErrorActionPreference = "Stop"
if (-not $Contact) { throw "Set PRIVORA_NETPROBE_CONTACT for Wikimedia first." }
$root = Split-Path -Parent $PSScriptRoot
$dir = Join-Path $root 'out\multi-bin'
$image = Join-Path $root 'out\controles-publicos\gato-neve-original.jpg'
if ((Get-FileHash -LiteralPath $image -Algorithm SHA1).Hash -ne '0a40637f60dc79f0c3aa67bcbd2ee28cdb3b08b9') { throw "Public fixture hash mismatch." }
$tmp = Join-Path $root ('out\wiki-check-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $tmp | Out-Null
foreach ($file in 'Privora.Core.dll','Privora.NetProbe.exe') { Copy-Item -LiteralPath (Join-Path $dir $file) -Destination $tmp }
$source=Join-Path $tmp 'WikiCheck.cs'
@'
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Privora.NetProbe;
namespace Privora.VisionHelper {
class WikiCheck {
 public static int Main(string[] args) {
  System.Net.ServicePointManager.SecurityProtocol = System.Net.SecurityProtocolType.Tls12;
  var proxy=Environment.GetEnvironmentVariable("HTTPS_PROXY");
  if(!string.IsNullOrEmpty(proxy)) System.Net.WebRequest.DefaultWebProxy=new System.Net.WebProxy(proxy);
  ContactStore.PathOverride=null;
  string contact=Environment.GetEnvironmentVariable("PRIVORA_NETPROBE_CONTACT");
  if(!Http.IsValidContact(contact)) return 2;
  Http.Contact=contact;
  VisionSource.KeyExists=t=>false;
  HelperCore.ReadKey=t=>null;
  byte[] image=File.ReadAllBytes(args[0]);
  using(var sha=System.Security.Cryptography.SHA1.Create())
   if(BitConverter.ToString(sha.ComputeHash(image)).Replace("-","")!="0A40637F60DC79F0C3AA67BCBD2EE28CDB3B08B9") return 3;
  var r=new SearchRequest {Image=image,FileName="gato-neve-original.jpg",StrictZeroCost=true,PublicAuthorized=true,VisionBillingAccepted=false};
  var ids=new HashSet<string>{"commons","enwiki","ptwiki"};
  var o=MultiSearch.Run(r,MultiSearch.DefaultSources(),ids,t=>true,TimeSpan.FromSeconds(90));
  foreach(var s in o.Sources) Console.WriteLine(s.SourceId+" "+s.State+" "+(s.Detail??"").Replace(contact,"[contact]"));
  Console.WriteLine("Unique results: "+o.Hits.Count);
  foreach(var h in o.Hits.Take(4)) Console.WriteLine(h.Best+" "+h.Url);
  return o.Sources.Count(s=>ids.Contains(s.SourceId)&&(s.State==SourceState.Found||s.State==SourceState.NoMatches))==3
   && o.Hits.Any(h=>h.Best==MatchKind.Exact && h.Url.Contains("Felis_catus-cat_on_snow"))
   && o.Hits.Any(h=>h.Best==MatchKind.EmbedsSameFile) ? 0:1;
 }
}
}
'@ | Set-Content -LiteralPath $source -Encoding UTF8
$exe=Join-Path $tmp 'Privora.VisionHelper.exe'
$sources=@((Join-Path $PSScriptRoot 'vision-helper\HelperCore.cs'), (Join-Path $PSScriptRoot 'vision-helper\MultiSearch.cs'))
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:exe /main:Privora.VisionHelper.WikiCheck "/out:$exe" "/r:$tmp\Privora.NetProbe.exe" "/r:$tmp\Privora.Core.dll" /r:System.Web.Extensions.dll $source $sources
if ($LASTEXITCODE) {throw "Compiler failed."}
$old=$env:PRIVORA_NETPROBE_CONTACT
try {
    $env:PRIVORA_NETPROBE_CONTACT=$Contact
    & $exe $image
    if ($LASTEXITCODE) {throw "Wikimedia integration check failed ($LASTEXITCODE)."}
} finally { $env:PRIVORA_NETPROBE_CONTACT=$old }
