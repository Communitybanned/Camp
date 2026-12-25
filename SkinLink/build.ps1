$ErrorActionPreference='Stop'
$mc="$env:APPDATA/.minecraft"
$j="$mc/runtime/java-runtime-gamma/windows/java-runtime-gamma/bin"
$lib="$mc/libraries"
$version='1.20.1-47.4.10'
$forge="$lib/net/minecraftforge/forge/$version/forge-$version"
$cp=@("$lib/net/minecraftforge/javafmllanguage/$version/javafmllanguage-$version.jar","$forge-client.jar","$lib/net/minecraft/client/1.20.1-20230612.114412/client-1.20.1-20230612.114412-srg.jar","$forge-universal.jar")
foreach($id in '1.20.1-forge-47.4.10','1.20.1'){
 foreach($l in (Get-Content "$mc/versions/$id/$id.json" -Raw|ConvertFrom-Json).libraries){
  if($l.name -notmatch 'natives-'){$cp+="$lib/"+$l.downloads.artifact.path}
 }
}
$out=".camp/skinbuild"
New-Item $out -ItemType Directory -Force|Out-Null
& "$j/javac.exe" -encoding UTF-8 -proc:none -cp ($cp -join ';') -d $out SkinLink/CampSkins.java SkinLink/ClientSide.java
if($LASTEXITCODE){throw 'javac'}
& "$j/jar.exe" cf SkinLink/CampSkins.jar -C $out camp -C SkinLink META-INF -C SkinLink pack.mcmeta
if($LASTEXITCODE){throw 'jar'}
