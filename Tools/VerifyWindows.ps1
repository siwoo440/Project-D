param([int]$Width = 1280, [int]$Height = 720) # 검증 해상도
$ErrorActionPreference = 'Stop' # 첫 실패 시 중단
$project = Split-Path -Parent $PSScriptRoot # 저장소 위치
$player = Join-Path $project 'Builds/QA/Project-D.exe' # 검증 전용 빌드
if (!(Test-Path -LiteralPath $player)) { throw 'WindowsBuild.QA 빌드 필요' } # 일반 실행 파일 보호
$previous = $env:PROJECT_D_PROFILE # 기존 환경 변수 보존
try # 독립 실행 환경
{
    $env:PROJECT_D_PROFILE = [guid]::NewGuid().ToString('N') # 실행별 고유 저장 영역
    $root = Join-Path $project ('Builds/Checks/' + $env:PROJECT_D_PROFILE) # 기록 보관 위치
    New-Item -Path $root -ItemType Directory -Force | Out-Null # 출력 폴더 생성
    foreach ($step in 'intro','resume','english') # 최초 진입과 재실행 두 번
    {
        $log = Join-Path $root ($step + '.log') # 실행 구간별 로그
        $options = "-screen-fullscreen 0 -screen-width $Width -screen-height $Height -journey $step -captures `"$root`" -logFile `"$log`"" # 검증 인자
        $process = Start-Process -FilePath $player -WindowStyle Hidden -ArgumentList $options -PassThru -Wait # 정상 종료까지 대기
        if ($process.ExitCode -ne 0 -or !(Select-String -LiteralPath $log -Quiet -SimpleMatch -Pattern "JOURNEY_OK $step")) { throw "검증 실패 $log" } # 종료 및 시나리오 확인
        if (!(Select-String -LiteralPath $log -Quiet -SimpleMatch -Pattern "JOURNEY_SAVE_OK $step")) { throw "저장 검증 실패 $log" } # 디스크 복원 대조
        Write-Output "통과 $step" # 구간별 결과
    }
    Write-Output $root # 결과 폴더 안내
}
finally # 실행 전 환경 복원
{
    $env:PROJECT_D_PROFILE = $previous # 기존 설정 복구
}
