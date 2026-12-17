# 안내 음성 wav 를 Windows 한국어 음성으로 다시 만든다. 아래 문구를 고치고 실행한 뒤 build.ps1 로 다시 빌드한다.
# 주의: Resources\Voice 안의 같은 이름 wav 를 덮어쓴다.
# 실행 파일만 받은 경우(이 파일이 게임 옆에 있을 때)에는 그 옆 Voice 폴더에 만든다.
$out=if(Test-Path "$PSScriptRoot\UnityPlayer.dll"){ "$PSScriptRoot\Voice" }else{ Join-Path (Split-Path $PSScriptRoot) "Assets\BusLicenseSim\Resources\Voice" }
New-Item -ItemType Directory -Force $out | Out-Null
Add-Type -AssemblyName System.Runtime.WindowsRuntime
[void][Windows.Media.SpeechSynthesis.SpeechSynthesizer,Windows.Media.SpeechSynthesis,ContentType=WindowsRuntime]
[void][Windows.Storage.Streams.DataReader,Windows.Storage.Streams,ContentType=WindowsRuntime]
$as=[System.WindowsRuntimeSystemExtensions].GetMethods() | Where-Object { $_.Name -eq 'AsTask' -and $_.GetParameters().Count -eq 1 -and $_.GetParameters()[0].ParameterType.Name -eq 'IAsyncOperation`1' } | Select-Object -First 1
function Await($op,$type){ $k=$as.MakeGenericMethod($type).Invoke($null,@($op)); $k.Wait(); $k.Result }
$s=New-Object Windows.Media.SpeechSynthesis.SpeechSynthesizer
$s.Voice=[Windows.Media.SpeechSynthesis.SpeechSynthesizer]::AllVoices | Where-Object Language -eq 'ko-KR' | Select-Object -First 1
if(-not $s.Voice){ '한국어 음성이 없습니다. Windows 설정 > 시간 및 언어 > 음성 에서 한국어 음성을 추가한 뒤 다시 실행하세요.'; exit 1 }
$lines=[ordered]@{
 ready='안전벨트를 착용하고, 출발 준비를 하십시오.'
 go='출발하십시오.'
 crank='굴절코스입니다.'
 scurve='곡선코스입니다.'
 tturn='방향전환코스입니다.'
 tpark='직각주차코스입니다.'
 accel='가속코스입니다.'
 parallel='평행주차코스입니다.'
 confirm='확인되었습니다.'
 dev_begin='정지 상태 운전장치 조작 능력을 점검합니다.'
 dev_gear_m='기어변속 능력을 점검합니다. 클러치를 밟고 기어를 넣었다가 중립으로 복귀하십시오.'
 dev_gear_a='기어변속 능력을 점검합니다. 브레이크를 밟고 주행 위치에 넣었다가 주차 위치로 복귀하십시오.'
 dev_light='전조등 조작 능력을 점검합니다. 전조등을 켜고 상향등으로 전환한 후 소등하십시오.'
 dev_sig_l='방향지시등 조작 능력을 점검합니다. 좌측 방향지시등을 켰다가 소등하십시오.'
 dev_sig_r='방향지시등 조작 능력을 점검합니다. 우측 방향지시등을 켰다가 소등하십시오.'
 dev_wiper='와이퍼 조작 능력을 점검합니다. 와이퍼를 작동시켰다가 소등하십시오.'
 emergency='<prosody rate="1.75" pitch="+12%">돌발! 돌발! 돌발!</prosody>'
 timeout='시간 초과. 오 점 감점입니다.'
 timeout10='시간 초과. 십 점 감점입니다.'
 minus1='일 점 감점입니다.'
 minus3='삼 점 감점입니다.'
 minus5='오 점 감점입니다.'
 minus10='십 점 감점입니다.'
 minus15='십오 점 감점입니다.'
 dq='실격입니다.'
 dqend='실격입니다. 시험을 종료합니다.'
 fail='불합격입니다. 시험을 종료합니다.'
 pass='이십이호차. 축하합니다. 합격입니다.'
 pass_gen='축하합니다. 합격입니다.'
 road_left='잠시 후 좌회전입니다.'
 road_right='잠시 후 우회전입니다.'
 road_uturn='잠시 후 유턴입니다.'
 road_tunnel='잠시 후 지하차도 진입입니다.'
 road_left_500='오백 미터 앞에서 좌회전입니다.'
 road_left_300='삼백 미터 앞에서 좌회전입니다.'
 road_left_150='백오십 미터 앞에서 좌회전입니다.'
 road_right_500='오백 미터 앞에서 우회전입니다.'
 road_right_300='삼백 미터 앞에서 우회전입니다.'
 road_right_150='백오십 미터 앞에서 우회전입니다.'
 road_uturn_500='오백 미터 앞에서 유턴입니다.'
 road_uturn_300='삼백 미터 앞에서 유턴입니다.'
 road_uturn_150='백오십 미터 앞에서 유턴입니다.'
 road_fast='사십 킬로미터 이상을 유지하세요.'
 road_straight='다음 안내 시까지 직진입니다.'
 road_left_now='좌회전입니다.'
 road_right_now='우회전입니다.'
 road_uturn_now='유턴입니다.'
 road_start='출발하십시오.'
 road_tunnel_now='지하차도 진입입니다.'
 road_end='시험을 종료합니다.'
}
foreach($k in $lines.Keys){
 $x="<speak version='1.0' xmlns='http://www.w3.org/2001/10/synthesis' xml:lang='ko-KR'>$($lines[$k])</speak>"
 $st=Await ($s.SynthesizeSsmlToStreamAsync($x)) ([Windows.Media.SpeechSynthesis.SpeechSynthesisStream])
 $rd=New-Object Windows.Storage.Streams.DataReader($st.GetInputStreamAt(0)); [void](Await ($rd.LoadAsync([uint32]$st.Size)) ([uint32]))
 $b=New-Object byte[] $st.Size; $rd.ReadBytes($b); [IO.File]::WriteAllBytes("$out\$k.wav",$b)
 $sr=[BitConverter]::ToInt32($b,24); $br=[BitConverter]::ToInt32($b,28)
 # 앞뒤 무음 확인용
 $pk=0; $first=-1; $last=0; for($i=46;$i+1 -lt $b.Length;$i+=2){ $v=[Math]::Abs([int][BitConverter]::ToInt16($b,$i)); if($v -gt $pk){$pk=$v}; if($v -gt 500){ if($first -lt 0){$first=$i}; $last=$i } }
 $d=12; while([Text.Encoding]::ASCII.GetString($b,$d,4) -ne 'data'){ $d+=8+[BitConverter]::ToInt32($b,$d+4) }; $d+=8
 $s0=[Math]::Max($d,$first-[int]($br*0.03)); $s0-=($s0-$d)%2; $s1=[Math]::Min($b.Length,$last+[int]($br*0.12)); $n=$s1-$s0; $n-=$n%2
 $o=New-Object byte[] (44+$n); [Array]::Copy([Text.Encoding]::ASCII.GetBytes('RIFF'),0,$o,0,4); [Array]::Copy([BitConverter]::GetBytes([int](36+$n)),0,$o,4,4); [Array]::Copy([Text.Encoding]::ASCII.GetBytes('WAVEfmt '),0,$o,8,8); [Array]::Copy([BitConverter]::GetBytes(16),0,$o,16,4); [Array]::Copy($b,20,$o,20,16); [Array]::Copy([Text.Encoding]::ASCII.GetBytes('data'),0,$o,36,4); [Array]::Copy([BitConverter]::GetBytes([int]$n),0,$o,40,4); [Array]::Copy($b,$s0,$o,44,$n)
 [IO.File]::WriteAllBytes("$out\$k.wav",$o); $b=$o
 "{0,-10} {1} Hz {2:0.00}s peak {3} speech {4:0.00}-{5:0.00}s" -f $k,$sr,($b.Length/$br),$pk,($first/$br),($last/$br)
}
