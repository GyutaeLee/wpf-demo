# wpf-demo · Windows 앱의 상태 표시와 통신 복구

**연결이 끊겼을 때 화면에 남은 값을 믿어도 될까요?** C#과 WPF로 만든 Windows 학습 프로젝트입니다. 같은 로컬 API와 통신이 끊겨도 사용자가 하던 작업에 따라 복구 방법이 달라집니다.

| 작업 | 연결이 끊기면 | 다시 연결되면 |
| --- | --- | --- |
| [실내 온도 확인](#가상-장비-모니터) | 마지막 온도와 시각을 남기고 알림 판정을 보류합니다. | 첫 실시간 입력부터 그래프와 판정을 새로 시작합니다. |
| [알림 조건 편집](#structured-text-프로젝트-편집기) | 파일에 저장한 입력과 기대값으로 계속 검사합니다. | 검사한 조건을 새 입력에 적용할 수 있습니다. |
| [장비 대여·반납](#장비-대여반납) | 대여 응답을 놓치면 새 요청을 막고 기존 요청을 보관합니다. | 같은 요청으로 재시도해 처리 결과를 확인하고 목록을 갱신합니다. |

[Windows에서 실행](#windows에서-실행) · [빌드와 UI 검증 결과](#windows-검증) · [프로젝트 구조와 코드](#프로젝트-구조)

## 두 예제를 만든 이유

처음에는 장비 대여 화면에서 **서버가 이미 처리했을 수 있는 요청**을 어떻게 복구할지 다뤘습니다. 다음에는 **사용자가 직접 작성한 조건**을 검사하는 편집기를 만들고, 수시로 바뀌는 입력에도 그 조건을 적용하도록 모니터를 연결했습니다.

대여 목록과 실내 온도는 독립된 가상 데이터입니다. 대여한 장비의 센서 정보는 수집하지 않습니다. 편집기와 모니터는 같은 실내 온도 예제와 평가기를 공유합니다.

## 가상 장비 모니터

**제어 프로젝트 → 저장된 사례 실행 → 실시간 모니터**를 선택합니다. 아래는 Windows에서 API를 중지하고 재시작한 과정을 네 장의 캡처로 묶은 GIF입니다.

![가상 장비의 알림 해제와 발생, API 중단 중 판정 보류, 재연결 후 수신 재개](docs/videos/monitor-recovery.gif)

- **31°C에서 알림이 꺼진 이유** — 예제는 온도 확인을 사용할 때만 30°C 이상에서 알립니다. 가상 장비가 31°C를 유지하면서 확인을 중지하면 알림이 해제됩니다.
- **재연결 후 그래프가 새로 시작하는 이유** — 연결이 끊긴 동안에는 온도가 어떻게 변했는지 알 수 없습니다. 이전 그래프를 지우고 새 입력을 첫 점으로 그립니다.

[알림 발생 화면](docs/screenshots/monitor-alarm.png) · [연결 중단 화면](docs/screenshots/monitor-offline.png) · [재연결 화면](docs/screenshots/monitor-restored.png) · [실행 기록](docs/evidence/monitor.json) · [HTTP와 WebSocket을 함께 쓴 이유](docs/monitoring.md#http와-websocket을-함께-쓰는-이유)

## Structured Text 프로젝트 편집기

앱 상단의 **제어 프로젝트**를 열고 실내 온도 알림 예제로 경계 조건을 확인해 보세요. ST는 제어 로직을 작성하는 텍스트 언어입니다.

1. **저장된 사례 실행**을 누르면 네 사례가 모두 통과합니다.
2. `RoomTempC >= 30`을 `RoomTempC > 30`으로 바꾸고 다시 실행합니다. 30°C에서만 계산값이 `FALSE`로 바뀌어 한 사례가 실패합니다.
3. `>= 30`으로 되돌리고 **저장된 사례 실행**을 다시 누르면 네 사례가 통과합니다. 기대값은 프로젝트에 따로 저장하고 계산이 끝난 뒤 비교합니다.

![Windows 앱에서 비교 연산자를 바꿨다가 되돌리며 경계값 테스트를 확인하는 과정](docs/videos/structured-text-boundary.gif)

**기존 세 사례가 놓친 오류**가 있었습니다. `>= 30`을 `= 30`으로 바꿔도 모두 통과했습니다. 31°C에서는 온도 확인을 중지하는 경우만 검사했기 때문입니다. 확인을 켠 31°C 사례를 추가한 뒤에는 3/4만 통과하고 **실시간 모니터**가 비활성화됩니다. [경계 초과 사례가 실패한 화면](docs/screenshots/structured-text-above-threshold.png)

소스와 신호 연결을 수정할 때마다 변수 타입과 입출력 방향을 검사합니다. 온도 변수 대신 `BOOL` 변수 `Enabled`를 넣고 진단을 선택하면 잘못된 비교 연산자로 이동합니다.

<details>
<summary>타입 오류 위치와 가상 신호 연결 화면 보기</summary>

![Structured Text 소스와 가상 신호 매핑, BOOL과 INT를 비교한 타입 진단](docs/screenshots/structured-text-diagnostic.png)

</details>

프로젝트 파일(`.stproj`)에 소스, 신호 연결, 입력과 기대값을 함께 저장합니다. **가상 입력 가져오기**로 로컬 API에서 한 시점의 값을 받아 **스냅샷 실행**을 누르면 같은 평가기로 출력을 계산합니다. 입력 조회가 실패하면 이전 스냅샷을 비우고, 파일에 저장된 사례는 계속 실행할 수 있습니다.

편집기는 ST 문법 일부를 지원하고 각 사례마다 함수 블록을 초기화해 한 번 실행합니다. [예제 프로젝트](examples/room-controller/project.json) · [ST 소스](examples/room-controller/Cooling.st) · [설계와 문법 범위](docs/structured-text.md) · [검사기](src/Shared/StructuredText/StCompiler.cs) · [테스트](tests/WpfDemo.Tests/StructuredTextTests.cs)

## 장비 대여·반납

**서버는 대여를 저장했는데 앱이 응답을 받지 못하면 어떻게 될까요?** 이때 화면에 남은 `사용 가능`은 요청을 보내기 전에 조회한 값입니다. [LostResponse 시나리오](docs/testing.md#windows에서-자동-시나리오-실행)는 서버를 실행한 채 첫 대여를 저장한 직후 응답만 끊습니다.

1. WPF 앱은 전송 전에 작업 ID와 요청 본문을 파일에 보관합니다.
2. 응답이 끊기면 목록과 상세에 **이전 조회 · 사용 가능**을 표시합니다. 새 대여·반납을 막고 **같은 요청으로 다시 시도** 버튼을 보여 줍니다.
3. 같은 ID와 본문으로 다시 요청하면 API는 저장해 둔 처리 결과를 돌려줍니다. 이 예제에서는 장비가 계속 선택돼 있어 앱이 목록과 해당 이력을 갱신하고 **대여 중**으로 표시합니다.

| 응답 유실 직후 | 재시도 후 |
| --- | --- |
| ![이전 조회 상태와 같은 요청으로 다시 시도 버튼](docs/screenshots/lending-unconfirmed.png) | ![재조회한 대여 중 상태와 한 건의 대여 이력](docs/screenshots/lending-recovered.png) |

Windows에서 같은 작업 ID로 **요청은 2회, 대여 이력은 1건**이었습니다. 재시도 전후의 대여 ID도 같았습니다. [실행 기록](docs/evidence/lost-response.json) · [복구 영상](docs/videos/lost-response-retry.mp4)

ViewModel은 화면 문구와 버튼 활성화 조건을 결정합니다. 요청 보관과 복구는 별도 클래스가 맡아 앱을 다시 열어도 같은 요청을 이어서 처리합니다. 서버는 장비 상태, 이력, 요청 결과를 SQLite 트랜잭션 하나에 저장합니다. [화면 상태](src/Shared/LendingViewModel.cs) · [요청 복구](src/Shared/PendingOperationWorkflow.cs) · [서버의 중복 처리 방지](src/WpfDemo.Api/LendingStore.cs)

<details>
<summary>기본 대여·반납 화면과 검색, 충돌 처리, 진단 보기</summary>

![장비 대여와 이력 화면](docs/screenshots/lending.png)

![장비 대여·반납 시연](docs/videos/basic.gif)

- 장비를 검색하고 상태별로 필터링합니다. 늦게 도착한 이전 검색 응답은 화면에 적용하지 않습니다.
- 다른 사용자가 먼저 대여하면 충돌을 알리고 최신 상태를 조회합니다.
- 오프라인에서는 캐시한 목록과 이력의 범위, 마지막 갱신 시각을 표시합니다.
- 진단 ZIP에 요청 ID, HTTP 상태, 소요 시간을 기록하고 요청 본문과 메모, 검색어는 제외합니다.

[대여·반납 영상](docs/videos/basic.mp4) · [시나리오와 상태 전이](docs/scenarios.md)

</details>

## 프로젝트 구조

대여 요청은 [보관과 재시도](src/Shared/PendingOperationWorkflow.cs)에서 [서버의 처리 결과 조회](src/WpfDemo.Api/LendingStore.cs)까지 따라갈 수 있습니다. 온도 알림은 [편집한 조건이 화면에 반영되는 경로](docs/monitoring.md#편집한-조건이-화면에-반영되는-경로)에서 시작하세요.

| 구성 | 역할 | 코드 |
| --- | --- | --- |
| WPF 클라이언트 · .NET Framework 4.8 | XAML과 MVVM으로 화면 상태, 버튼 활성화, 오류 안내를 관리합니다. 온도 그래프는 WPF 도형으로 그립니다. | [대여 화면](src/WpfDemo.Client/MainWindow.xaml) · [상태 배지](src/WpfDemo.Client/Controls/StatusBadge.cs) · [모니터 ViewModel](src/WpfDemo.Client/Monitoring/MonitorViewModel.cs) |
| 조건 편집과 평가 | Structured Text(ST) 문법 일부를 검사하고, 저장한 사례와 실시간 입력을 같은 코드로 평가합니다. | [편집기](src/WpfDemo.Client/StructuredText/StEditorViewModel.cs) · [검사기](src/Shared/StructuredText/StCompiler.cs) |
| 로컬 API · ASP.NET Core .NET 10 | 대여·반납 결과는 SQLite에 저장합니다. 가상 온도와 사용 여부는 HTTP로 처음 조회하고 WebSocket으로 계속 받습니다. | [HTTP API](src/WpfDemo.Api/Program.cs) · [송신](src/WpfDemo.Api/SimulatorStream.cs) · [수신](src/WpfDemo.Client/Monitoring/SimulatorFeed.cs) |
| Windows 검증 | MSTest로 로직과 API를 확인하고 WinAppCLI로 실제 WPF 앱을 조작합니다. | [테스트](tests/WpfDemo.Tests) · [워크플로](.github/workflows/windows.yml) |

이 프로젝트는 로컬 시뮬레이터에서 확인했습니다. 실제 PLC 제어, 산업용 프로토콜 구현과 IEC 61131-3 표준 적합성 검증은 범위 밖입니다.

## Windows 검증

.NET Framework 4.8 WPF 빌드, MSTest 92개, UI 시나리오 8개(대여 6개, 편집기 1개, 모니터 1개)를 통과했습니다. [검증한 커밋 `bc15527`](https://github.com/GyutaeLee/wpf-demo/commit/bc1552773b2e2bf604e80e3adadbbd33802719d9) · [Windows 전체 검증](https://github.com/GyutaeLee/wpf-demo/actions/runs/48980805526)

| 검증 상황 | 확인한 결과 |
| --- | --- |
| 실시간 모니터 | 알림 발생·해제, API 중단 후 판정 보류, 자동 재연결, 사례 실패 시 모니터 실행 차단 |
| 응답 유실 후 재시도 및 앱 재시작 복구 | 각 시나리오에서 같은 작업 ID로 요청 2회, 대여 이력 1건 |
| 같은 장비에 대한 대여 충돌 | 한 건만 저장되고 두 번째 클라이언트에 변경 안내 표시 |
| 대량 조회 | 장비 10,000개와 이력 20,000건을 각각 50개씩 조회 |
| ST 편집과 가상 입력 | 사례 통과 수의 변화(4 → 3 → 4), 진단 선택 후 편집기 포커스 복귀, 새 프로세스에서 재열기, API 중단 중 사례 실행과 복구 후 스냅샷 평가 |

[타입 오류 화면](docs/screenshots/structured-text-diagnostic.png)에서 `>=`가 선택된 것을 확인할 수 있습니다. 모니터와 편집기 GIF는 위 Windows 실행에서 캡처한 화면을 순서대로 묶었습니다. 대여 응답 유실 화면과 기록은 [이전 Windows 실행](https://github.com/GyutaeLee/wpf-demo/actions/runs/48965330281)에서 가져왔습니다.

[Windows 자동화 코드](scripts/Start-Demo.ps1) · [자동 검증과 수동 확인의 범위](docs/testing.md)

## Windows에서 실행

1. [Windows x64 실행 파일과 검증 자료](https://github.com/GyutaeLee/wpf-demo/actions/runs/48980805526/artifacts/16619785597)에서 `wpf-demo-windows-demo.zip`을 꺼내 압축을 풉니다.
2. 압축을 푼 폴더에서 PowerShell 창을 열어 API를 실행합니다.

   ```powershell
   .\api\WpfDemo.Api.exe
   ```

3. 같은 폴더에서 새 PowerShell 창을 열어 WPF 앱을 실행합니다.

   ```powershell
   .\client\WpfDemo.exe
   ```

WPF 앱을 실행하려면 .NET Framework 4.8 이상이 필요합니다. 자세한 절차는 [테스트 안내](docs/testing.md)에 있습니다.

이전 버전은 [대여·반납 전용 릴리스](https://github.com/GyutaeLee/wpf-demo/releases/tag/v0.2.0)에서 받을 수 있습니다. 편집기와 모니터를 실행하려면 위 Windows 검증 패키지를 사용하세요.
