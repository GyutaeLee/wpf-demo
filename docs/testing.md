# 실행과 확인

## Windows에서 앱 실행

1. [Windows x64 실행 패키지](../README.md#windows에서-실행)를 내려받아 압축을 풉니다.
2. 압축을 푼 폴더에서 PowerShell 창 두 개를 엽니다.
3. 첫 창에서 API를 실행하고, 두 번째 창에서 WPF 앱을 실행합니다.

```powershell
.\api\WpfDemo.Api.exe
```

```powershell
.\client\WpfDemo.exe
```

API는 `http://127.0.0.1:5187`에서 실행됩니다. API에는 런타임이 포함되어 있고, WPF 앱에는 .NET Framework 4.8 이상이 필요합니다. Visual Studio는 필요하지 않습니다. 기본 데이터는 `%LOCALAPPDATA%\wpf-demo\server`와 `%LOCALAPPDATA%\wpf-demo\client`에 각각 저장됩니다. 서버 DB를 유지하면 대여·반납 결과도 다음 실행에 남습니다.

모니터는 **제어 프로젝트 → 저장된 사례 실행 → 실시간 모니터** 순서로 엽니다.

## Windows 검증 자료

[검증한 코드](https://github.com/GyutaeLee/wpf-demo/commit/dc0831c504b29319ab91102ef733ce1b7fb8bb1f) · [Windows 실행 결과](https://github.com/GyutaeLee/wpf-demo/actions/runs/48986372945) · [UI 자동화 스크립트](../scripts/Start-Demo.ps1)

README의 두 GIF는 위 실행에서 캡처한 화면을 각각 네 장씩 묶었습니다. 상단의 순서와 설명은 GIF에만 표시됩니다. [대여 복구 화면](scenarios.md#대여-복구-화면)과 [요청 기록](evidence/lost-response.json)도 같은 실행에서 가져왔습니다.

## PR 자동 검증

PR을 열거나 다시 열 때, 새 커밋을 푸시할 때 [PR checks](../.github/workflows/pr.yml)가 실행됩니다. 같은 PR에서 진행 중인 이전 검사는 취소됩니다.

PR의 **Checks** 탭에서 Windows에서 실행한 ViewModel·API 테스트와 WPF Release 빌드 결과를 확인합니다. 화면 동작이나 성능을 확인하려면 아래 수동 워크플로에서 PR 브랜치를 선택합니다.

## GitHub Actions에서 Windows 화면 보기

[Windows workflow](https://github.com/GyutaeLee/wpf-demo/actions/workflows/windows.yml)에서 `Run workflow`를 눌러 검증할 브랜치를 선택합니다. `All`은 UI 시나리오 8개를 실행하고 대용량 데이터 조회 성능도 측정합니다. 편집기만 확인할 때는 `StructuredText`, 실시간 알림과 재연결만 확인할 때는 `Monitor`를 선택합니다. 모두 WPF 빌드와 자동 테스트를 실행합니다.

실행 결과 페이지에서 `wpf-demo-windows` 아티팩트를 내려받습니다. 실행 ZIP, 테스트 결과, 시나리오별 `runs` 폴더가 들어 있습니다. 시나리오 폴더에는 PNG 캡처와 `result.json`이 있으며, 대여 시나리오의 녹화는 MP4로 저장합니다. 아티팩트는 해당 Actions 실행에 연결됩니다. 아티팩트는 기본 90일 보관되며 저장소 설정에 따라 기간이 달라질 수 있습니다. [GitHub 보관 안내](https://docs.github.com/en/actions/how-tos/manage-workflow-runs/remove-workflow-artifacts)

Mac에서도 캡처와 영상을 내려받아 볼 수 있습니다. [장비 대여 릴리스의 Windows 실행](https://github.com/GyutaeLee/wpf-demo/actions/runs/37271558473)은 MSTest 56개와 여섯 UI 시나리오를 통과했습니다.

## Windows에서 자동 시나리오 실행

자동 시연에는 PowerShell 7과 WinAppCLI 0.7.0이 필요합니다. WinAppCLI는 `winget install --id Microsoft.WinAppCLI --version 0.7.0`으로 설치할 수 있습니다. 수동으로 실행한 API와 앱을 종료하고 실행 패키지의 최상위 폴더에서 확인하려는 명령 하나를 실행합니다.

```powershell
pwsh -ExecutionPolicy Bypass -File .\scripts\Start-Demo.ps1 -Scenario Basic
pwsh -ExecutionPolicy Bypass -File .\scripts\Start-Demo.ps1 -Scenario LostResponse
pwsh -ExecutionPolicy Bypass -File .\scripts\Start-Demo.ps1 -Scenario StructuredText
pwsh -ExecutionPolicy Bypass -File .\scripts\Start-Demo.ps1 -Scenario Monitor
pwsh -ExecutionPolicy Bypass -File .\scripts\Start-Demo.ps1 -Scenario All
```

`All`은 `Basic`, `ConcurrentLoan`, `LostResponse`, `ApiDown`, `RestartRecovery`, `LargeList`, `StructuredText`, `Monitor`를 차례로 실행합니다. 각 실행은 `runs` 아래 새 폴더에 결과와 캡처를 남기며, 대량 목록 시나리오는 별도 데이터베이스에 장비 10,000개와 이력 20,000건을 준비합니다. 스크립트는 포트 `5187`을 이미 사용 중이면 기존 프로세스를 건드리지 않고 중단합니다.

응답 유실을 재현했다면 `runs/LostResponse-*` 폴더를 엽니다. `screenshots`에서 재시도 전후의 상태 배지를 비교하고, `result.json`의 `evidence.loggedAttempts`에서 서버가 기록한 요청 횟수를 확인합니다. `beforeRetry`와 `afterRetry`의 `borrowEvents`가 모두 1이고 `activeLoanId`가 같으면 기존 대여 한 건이 유지된 것입니다. [Windows 실행 기록 예시](evidence/lost-response.json)

`runs/Monitor-*`에는 알림 해제·발생, API 중단, 재연결, 경계 초과 사례 실패 화면이 순서대로 저장됩니다. [판정 보류와 재연결 기록](evidence/monitor.json)은 Windows 자동화로 확인한 항목을 담습니다. 이벤트 필터와 시각 역행, 지연된 입력 처리는 [ViewModel 테스트](../tests/WpfDemo.Tests/MonitoringTests.cs)로 확인합니다.

## 테스트와 검증 범위

저장소 루트에서 ViewModel·API 테스트를 실행합니다.

```sh
dotnet test tests/WpfDemo.Tests/WpfDemo.Tests.csproj -c Release
```

[테스트 프로젝트](../tests/WpfDemo.Tests/WpfDemo.Tests.csproj)는 .NET 10을 대상으로 합니다. `Compile Include`로 클라이언트의 ViewModel·통신 코드를 가져오고 `ProjectReference`로 API를 참조합니다. 같은 소스의 상태 전이를 macOS에서도 검사할 수 있습니다. XAML 바인딩과 실제 .NET Framework 4.8 런타임 동작은 Windows에서 WPF 앱을 별도로 빌드하고 UI 시나리오로 확인합니다.

| 확인 항목 | 자동 확인 | 남은 확인 |
| --- | --- | --- |
| ViewModel·API | 검색·필터, 입력 검증, 중복·동시 요청, 저장·복구 흐름 | — |
| WPF 화면 | .NET Framework 4.8 빌드, 키보드 흐름, 작은 창과 최대화 상태의 주요 컨트롤 위치 | 실제 화면에서 글자가 잘 읽히는지 |
| Windows 접근성 | 자동 UI 조작과 요소 이름 일부 | 100%·150% 배율, Narrator, 고대비는 [수동 확인 목록](manual-windows-check.md) 참고 |

작은 창 검사는 주요 컨트롤이 창 안에 있는지 검사합니다. 실제 디스플레이 배율별 가독성을 보장하지는 않습니다.

Windows x64 러너에서 각 API에 준비 요청을 2회 보낸 뒤 7회씩 측정했습니다. 장비 10,000개와 이력 20,000건을 준비하고 첫 50개를 조회했을 때 로컬 HTTP 응답 시간의 중앙값은 장비 목록 1.70ms, 대여 이력 11.37ms였습니다. 측정 범위는 해당 러너의 API 호출입니다. 측정값과 환경은 `performance/large-profile.json`에서 확인할 수 있습니다. [측정에 사용한 Windows 실행](https://github.com/GyutaeLee/wpf-demo/actions/runs/48986372945)
