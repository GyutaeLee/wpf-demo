# wpf-demo

C#과 WPF로 **장비 대여·반납 화면**을 만들면서, 통신이 끊겨도 작업을 중복 처리하지 않고 복구하는 방법을 다뤘습니다. 이후 사용자가 제어 조건을 직접 작성하고 가상 신호로 검증할 수 있도록 **Structured Text(ST) 편집기**를 추가했습니다.

두 화면은 같은 로컬 API를 사용합니다. 장비와 신호는 모두 가상 데이터입니다.

| 화면 | 연결이 끊겼을 때 | 복구 확인 |
| --- | --- | --- |
| [장비 대여·반납](#장비-대여반납) | 이전 조회값을 표시하고 새 대여·반납을 막습니다. | 같은 요청을 재전송해도 대여 이력은 한 건입니다. |
| [Structured Text 편집기](#structured-text-프로젝트-편집기) | 가상 입력 조회가 실패해도 프로젝트에 저장한 사례는 실행할 수 있습니다. | 새 입력을 가져와 같은 제어 코드로 계산합니다. |

[Windows에서 실행](#windows에서-실행) · [검증 결과](#windows-검증)

## 장비 대여·반납

**서버는 대여를 저장했는데 앱이 응답을 받지 못하면 어떻게 될까요?** 이때 화면에 남은 `사용 가능`은 요청을 보내기 전에 조회한 값입니다.

1. WPF 앱은 전송 전에 작업 ID와 요청 본문을 파일에 보관합니다.
2. 응답이 끊기면 목록과 상세에 **이전 조회 · 사용 가능**을 표시합니다. 새 대여·반납을 막고 **같은 요청으로 다시 시도** 버튼을 보여 줍니다.
3. 같은 ID와 본문으로 다시 요청하면 API는 저장해 둔 처리 결과를 돌려줍니다. 앱은 장비와 이력을 다시 조회해 **대여 중**으로 표시합니다.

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

## Structured Text 프로젝트 편집기

앱 상단의 **제어 프로젝트**를 열고 실내 온도 알림 예제로 경계 조건을 확인해 보세요. ST는 제어 로직을 작성하는 텍스트 언어입니다.

1. **저장된 사례 실행**을 누르면 세 사례가 모두 통과합니다.
2. `RoomTempC >= 30`을 `RoomTempC > 30`으로 바꾸고 다시 실행합니다. 온도 30에서만 계산값이 `FALSE`로 바뀌어 한 사례가 실패합니다.
3. `>=`로 되돌리면 세 사례가 다시 통과합니다. 기대값은 프로젝트에 따로 저장하고 계산이 끝난 뒤 비교합니다.

![Windows 앱에서 비교 연산자를 바꿨다가 되돌리며 경계값 테스트를 확인하는 과정](docs/videos/structured-text-boundary.gif)

소스와 신호 연결을 수정할 때마다 변수 타입과 입출력 방향을 검사합니다. 온도 변수 대신 `BOOL` 변수 `Enabled`를 넣고 진단을 선택하면 잘못된 비교 연산자로 이동합니다.

<details>
<summary>타입 오류 위치와 가상 신호 연결 화면 보기</summary>

![Structured Text 소스와 가상 신호 매핑, BOOL과 INT를 비교한 타입 진단](docs/screenshots/structured-text-diagnostic.png)

</details>

프로젝트 파일(`.stproj`)에 소스, 신호 연결, 입력과 기대값을 함께 저장합니다. **가상 입력 가져오기**로 로컬 API에서 한 시점의 값을 받아 **스냅샷 실행**을 누르면 같은 평가기로 출력을 계산합니다. 입력 조회가 실패하면 이전 스냅샷을 비우고, 파일에 저장된 사례는 계속 실행할 수 있습니다.

편집기는 ST 문법 일부를 지원하고 각 사례마다 함수 블록을 초기화해 한 번 실행합니다. [예제 프로젝트](examples/room-controller/project.json) · [ST 소스](examples/room-controller/Cooling.st) · [설계와 문법 범위](docs/structured-text.md) · [검사기](src/Shared/StructuredText/StCompiler.cs) · [테스트](tests/WpfDemo.Tests/StructuredTextTests.cs)

## Windows 검증

.NET Framework 4.8 WPF 빌드, MSTest 83개, UI 시나리오 7개(대여 6개, 편집기 1개)를 통과했습니다. [검증한 커밋 `cecaa2d`](https://github.com/GyutaeLee/wpf-demo/commit/cecaa2d30ca5618cccc921e6a9885e31e828c8cb) · [Windows 전체 검증](https://github.com/GyutaeLee/wpf-demo/actions/runs/48965330281)

| 검증 상황 | 확인한 결과 |
| --- | --- |
| 응답 유실 후 재시도 및 앱 재시작 복구 | 각 시나리오에서 같은 작업 ID로 요청 2회, 대여 이력 1건 |
| 같은 장비에 대한 대여 충돌 | 한 건만 저장되고 두 번째 클라이언트에 변경 안내 표시 |
| 대량 조회 | 장비 10,000개와 이력 20,000건을 각각 50개씩 조회 |
| ST 편집과 가상 입력 | 경계값 실패·복구, 진단 위치 이동, 저장 후 새 프로세스에서 열기, API 중단 중 사례 실행과 재연결 후 스냅샷 평가 |

편집기 GIF와 타입 진단 화면은 초기 구현 커밋 `83a3f3d`에서 캡처했습니다. [편집기 화면 캡처 실행](https://github.com/GyutaeLee/wpf-demo/actions/runs/48831112069) · [Windows 자동화 코드](scripts/Start-Demo.ps1)

## Windows에서 실행

1. [Windows x64 실행 파일과 검증 자료](https://github.com/GyutaeLee/wpf-demo/actions/runs/48965330281/artifacts/16613093881)에서 `wpf-demo-windows-demo.zip`을 꺼내 압축을 풉니다.
2. 압축을 푼 폴더에서 PowerShell 창을 열어 API를 실행합니다.

   ```powershell
   .\api\WpfDemo.Api.exe
   ```

3. 같은 폴더에서 새 PowerShell 창을 열어 WPF 앱을 실행합니다.

   ```powershell
   .\client\WpfDemo.exe
   ```

WPF 앱을 실행하려면 .NET Framework 4.8 이상이 필요합니다. 자세한 절차는 [테스트 안내](docs/testing.md)에 있습니다.

## 기술 구성

WPF 앱은 .NET Framework 4.8과 XAML, 직접 작성한 MVVM 구조로 만들었습니다. `StatusBadge`는 목록과 상세에서 쓰는 Custom Control입니다. 서버는 ASP.NET Core .NET 10 Minimal API이며 SQLite에 장비와 대여 이력을 저장합니다.

Windows 워크플로는 Actions에서 직접 실행합니다. 기존 장비 대여 기능은 .NET Framework 4.8 빌드, MSTest 56개와 여섯 UI 시나리오를 확인한 릴리스로도 실행할 수 있습니다. [기존 Windows 실행 기록](https://github.com/GyutaeLee/wpf-demo/actions/runs/37271558473) · [장비 대여 데모 Release](https://github.com/GyutaeLee/wpf-demo/releases/tag/v0.2.0)

설계와 범위는 [시나리오 문서](docs/scenarios.md), 실행 절차와 검증 범위는 [테스트 안내](docs/testing.md)에 정리했습니다. 실제 Windows에서 확인할 항목은 [수동 확인 목록](docs/manual-windows-check.md)을 참고하세요.
