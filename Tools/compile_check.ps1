# Offline compile check for the CardGame project.
# Compiles Assets\Scripts with the Roslyn bundled in the Tuanjie/Unity editor, so you can
# catch C# errors without opening the editor. Usage:
#   powershell -NoProfile -ExecutionPolicy Bypass -File compile_check.ps1
param([switch]$Editor)

$ErrorActionPreference = 'Stop'
$U    = 'D:\unity\Editor\2022.3.62t7\Editor\Data'
$PROJ = Resolve-Path (Join-Path $PSScriptRoot '..')
$out  = Join-Path $env:TEMP 'cardgame_compilecheck.dll'

$refs = @()
$refs += (Get-ChildItem "$U\Managed\UnityEngine" -Filter *.dll | ForEach-Object FullName)
$refs += "$U\NetStandard\ref\2.1.0\netstandard.dll"
$refs += (Get-ChildItem "$U\NetStandard\compat\2.1.0\shims\netfx" -Filter *.dll | ForEach-Object FullName)
$refs += (Get-ChildItem "$U\NetStandard\compat\2.1.0\shims\netstandard" -Filter *.dll | ForEach-Object FullName)

$sa = Join-Path $PROJ 'Library\ScriptAssemblies'
foreach ($n in 'Unity.TextMeshPro.dll','UnityEngine.UI.dll') {
    $p = Join-Path $sa $n
    if (Test-Path $p) { $refs += $p }
}
$dlls = Get-ChildItem (Join-Path $PROJ 'Assets\Plugins') -Recurse -Filter *.dll -ErrorAction SilentlyContinue |
        Where-Object { $_.FullName -notmatch '\\Editor\\' }
$refs += ($dlls | ForEach-Object FullName)
# 2022.3 的 UnityEditor API 都在 UnityEditor.*Module.dll 里（已被上面 Managed\UnityEngine 的 *.dll 收进来），
# 再加 monolithic 的 Managed\UnityEditor.dll 会出现 CS0433「类型同时存在于两个程序集」。
# 所以 -Editor 模式只需要额外保证 Editor 源文件参与编译，不再追加那个 dll。
if ($Editor) { $refs += (Get-ChildItem "$U\Managed\UnityEngine" -Filter 'UnityEditor.*Module.dll' | ForEach-Object FullName) }

$src = @()
$src += Get-ChildItem (Join-Path $PROJ 'Assets\Scripts') -Recurse -Filter *.cs |
        Where-Object { ($_.FullName -match '\\Editor\\') -eq [bool]$Editor } |
        ForEach-Object FullName
# DOTween 的扩展模块（DOFade / DOAnchorPos 等）也在这个工程里，必须一起编
$src += Get-ChildItem (Join-Path $PROJ 'Assets\Plugins') -Recurse -Filter *.cs |
        Where-Object { $_.FullName -notmatch '\\Editor\\' } |
        ForEach-Object FullName
if (@($src).Count -eq 0) { Write-Host 'no scripts found'; exit 1 }

$argList = @('-nologo','-target:library','-langversion:9.0','-nostdlib+',
             '-nowarn:0169,0414,0649,0219,0067',"-out:$out")
foreach ($r in ($refs | Select-Object -Unique)) { $argList += "-r:$r" }
$argList += $src

Write-Host ('refs=' + @($refs).Count + '  src=' + @($src).Count)
$res = & dotnet "$U\DotNetSdkRoslyn\csc.dll" @argList 2>&1
$errs = @($res | Where-Object { $_ -match ': error ' })
$warns = @($res | Where-Object { $_ -match ': warning ' })
if ($errs.Count -gt 0) { $res | Select-Object -First 80; Write-Host ('FAILED: ' + $errs.Count + ' error(s)'); exit 1 }
if ($warns.Count -gt 0) { Write-Host ('warnings: ' + $warns.Count); $warns | Select-Object -First 10 }
Write-Host 'OK (0 errors)'
