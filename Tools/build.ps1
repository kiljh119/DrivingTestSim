# 배포용 실행 파일을 다시 만든다: Build\BusLicenseSim.exe
. "$PSScriptRoot\hidden.ps1"
$proj=Split-Path $PSScriptRoot
$unity="C:\Program Files\Unity 6000.6.12f1\Editor\Unity.exe"
if(-not (Test-Path $unity)){ "Unity 를 찾을 수 없습니다: $unity (이 파일 위쪽의 경로를 고치세요)"; exit 1 }
$exe="$proj\Build\BusLicenseSim.exe"
if(Get-Process BusLicenseSim -ErrorAction SilentlyContinue | Where-Object Path -eq $exe){ "게임이 켜져 있습니다. 닫고 다시 실행하세요."; exit 1 }
if(Test-Path "$proj\Temp\UnityLockfile"){ try{ $h=[IO.File]::Open("$proj\Temp\UnityLockfile",'Open','ReadWrite','None'); $h.Close() }catch{ "Unity 편집기가 이 프로젝트를 열고 있습니다. 닫고 다시 실행하세요."; exit 1 } }
$log="$env:TEMP\BusLicenseSim_build.log"
"빌드 중..."
# Unity 는 -batchmode 여도 포커스를 빼앗으므로 숨은 바탕화면에서 돌린다
$code=[HiddenRun]::Run($unity, "-batchmode -projectPath `"$proj`" -executeMethod BusSim.EditorTools.BuildTool.Build -logFile `"$log`"", 1200000)
Select-String $log -Pattern "error CS|\[BuildTool\]|Shader error" | ForEach-Object Line | Select-Object -Unique -First 30
"빌드 종료 코드 $code (0 = 성공), 로그: $log"
exit $code