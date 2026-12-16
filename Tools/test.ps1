# 자동 시험. 임시 사본(%TEMP%\BusLicenseSimTest)에서 빌드하고 실행하므로 원본과 Build 폴더는 바뀌지 않는다.
#   test.ps1          전체: 가상 패드 시험 + 실전 시험 2회 자동 주행과 감점 시험. 약 7~8분
#   test.ps1 -Quick   짧게: 음성 로드, 사이렌, 패드 연결/해제, 창 크기 (화면 캡처 있음)
#   test.ps1 -Bus     1종 대형 실전 주행 2회만. 약 3분
#   test.ps1 -Road    도로주행 코스: 경로를 따라 달리며 연석·높이 점검과 화면 캡처. 약 3분
#   test.ps1 -Look    모습 점검: 운전석 사방·차 바깥·신호등·주변 화면 캡처만. 약 1분
# 시험 프로그램은 숨은 바탕화면에서 소리 없이 돈다(hidden.ps1). 작업 중인 화면에 창이 뜨지 않는다.
param([switch]$Quick,[switch]$Bus,[switch]$Look,[switch]$Road)
. "$PSScriptRoot\hidden.ps1"
$proj=Split-Path $PSScriptRoot
$unity="C:\Program Files\Unity 6000.6.12f1\Editor\Unity.exe"
if(-not (Test-Path $unity)){ "Unity 를 찾을 수 없습니다: $unity (이 파일 위쪽의 경로를 고치세요)"; exit 1 }
$t="$env:TEMP\BusLicenseSimTest"
foreach($x in 'Assets','ProjectSettings','Packages'){ robocopy "$proj\$x" "$t\$x" /MIR /XF SelfTest.cs SelfTest.cs.meta /NFL /NDL /NJH /NJS /NP | Out-Null }
Copy-Item "$PSScriptRoot\SelfTest\SelfTest.cs" "$t\Assets\SelfTest.cs" -Force
"빌드 중... (처음에는 몇 분 걸릴 수 있음)"
$log="$t\build.log"
# Unity 는 -batchmode 여도 포커스를 빼앗으므로 숨은 바탕화면에서 돌린다
$code=[HiddenRun]::Run($unity, "-batchmode -projectPath `"$t`" -executeMethod BusSim.EditorTools.BuildTool.Build -logFile `"$log`"", 1200000)
Select-String $log -Pattern "error CS|\[BuildTool\]|Shader error" | ForEach-Object Line | Select-Object -Unique -First 30
if($code -ne 0){ "빌드 실패, 로그: $log"; exit 1 }
$b="$t\Build"; $res="$b\shots\log.txt"
# 시험 프로그램을 한 번 실행하고 문제가 없으면 $true
function Invoke-Sim($title,$simArgs,$sec,$runs){
  Write-Host "--- $title (최대 $([int]($sec/60))분)"
  if(Test-Path $res){ Remove-Item $res }
  $code=[HiddenRun]::Run("$b\BusLicenseSim.exe", (($simArgs+@("-simtest","-logFile","`"$b\player.log`"")) -join ' '), $sec*1000)
  if($code -eq -999){ Write-Host "시간 초과로 시험 프로그램을 멈췄습니다" }
  if(-not (Test-Path $res)){ Write-Host "결과 파일이 없습니다. $b\player.log 를 보세요."; return $false }
  $lines=@(Get-Content $res -Encoding UTF8 | Where-Object { $_ -notmatch 'Failed to capture screen shot' })
  Copy-Item $res "$t\log_$title.txt" -Force
  $lines | Where-Object { $_ -match '^tasks|^ROAD|EXAM RUN|NO PATH|TIMEOUT|\[Err|\[Exc|fps|^QUICK|^VOICE|^CLIP|^AUDIO|^PAD|^PHONE|^NEG|^DONE' } | ForEach-Object { Write-Host $_ }
  $done=@($lines -match '^DONE').Count -gt 0; $bad=@($lines -cmatch '\[Err|\[Exc|NO PATH|TIMEOUT').Count
  $pass=@($lines -match 'EXAM RUN \d+ finished=True passed=True score=100').Count
  $ok=$done -and $bad -eq 0 -and $pass -eq $runs
  Write-Host "--- $title 결과: $(if($ok){'통과'}else{'실패'}) (오류 줄 $bad, 100점 주행 $pass / $runs) 로그: $t\log_$title.txt"
  return $ok
}
$win="-screen-width","1600","-screen-height","900","-screen-fullscreen","0"
if($Bus){ $ok=Invoke-Sim "bus" @("-batchmode","-full","-bus") 400 2 }
elseif($Road){ $ok=Invoke-Sim "road" ($win+"-road") 400 0 }
elseif($Look){ $ok=Invoke-Sim "look" ($win+"-look") 150 0 }
elseif($Quick){ $ok=Invoke-Sim "quick" ($win+"-quick") 120 0 }
else {
  $ok1=Invoke-Sim "pad" ($win+"-pad") 240 0
  $ok2=Invoke-Sim "full" @("-batchmode","-full") 900 6
  $ok=$ok1 -and $ok2
}
"전체 결과: $(if($ok){'통과'}else{'실패'})   화면 캡처: $b\shots"
if(-not $ok){ exit 1 }