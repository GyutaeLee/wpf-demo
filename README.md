# wpf-demo

장비 대여·반납과 가상 I/O 기반 Structured Text 프로젝트 편집을 보여주는 WPF 앱입니다. 두 기능은 같은 로컬 API를 사용하며, 화면의 장비와 입력값은 가상 데이터입니다.

## Structured Text 프로젝트 편집기

앱 상단의 **제어 프로젝트**를 열면 실내 온도 예제가 표시됩니다. ST 소스를 수정하고, 변수 타입과 가상 신호 연결을 검사한 뒤, 저장된 사례나 로컬 API에서 가져온 입력으로 출력을 확인할 수 있습니다. 진단을 선택하면 해당 토큰이나 매핑 행으로 이동합니다.

입력 `30`과 기대값 `TRUE`를 고정하고 `>=`를 `>`로 바꾸면 계산값이 `FALSE`가 되어 해당 사례가 실패합니다. 소스를 되돌리면 다시 통과합니다.

![Windows 앱에서 비교 연산자를 바꿨다가 되돌리며 경계값 테스트를 확인하는 과정](docs/videos/structured-text-boundary.gif)

온도 변수 자리에 `BOOL` 변수인 `Enabled`를 넣으면 비교 연산자에 타입 진단이 표시됩니다.

![Structured Text 소스와 가상 신호 매핑, BOOL과 INT를 비교한 타입 진단](docs/screenshots/structured-text-diagnostic.png)

편집기는 ST의 일부를 지원합니다. 각 사례는 새로 초기화한 함수 블록을 한 번 실행해 계산값과 기대값을 비교합니다. [예제 프로젝트](examples/room-controller/project.json) · [ST 소스](examples/room-controller/Cooling.st) · [설계와 문법 범위](docs/structured-text.md) · [검사기 코드](src/Shared/StructuredText/StCompiler.cs) · [테스트](tests/WpfDemo.Tests/StructuredTextTests.cs)

현재 `main`과 동일한 코드로 Windows에서 .NET Framework 4.8 WPF 빌드, MSTest 83개, UI 시나리오 7개(대여 6개, ST 편집기 1개)를 통과했습니다. 대규모 데이터의 페이지 조회 측정도 완료했습니다. [검증한 커밋 `1fa8245`](https://github.com/GyutaeLee/wpf-demo/commit/1fa82450584ff4ade3a82ed4811be44db3b829c4) · [Windows 전체 검증](https://github.com/GyutaeLee/wpf-demo/actions/runs/48906487873)

편집기 UI 검증에서 경계값 결과 변화와 복구, 타입 진단으로 이동, 앱 재실행 후 프로젝트 복원, API 중단 중 사례 실행과 재연결 후 스냅샷 평가를 확인했습니다. 위 GIF와 스크린샷은 초기 구현 커밋 `83a3f3d`의 실행에서 캡처했습니다. [화면 캡처 실행](https://github.com/GyutaeLee/wpf-demo/actions/runs/48831112069)

## 장비 대여·반납

![장비 대여와 이력 화면](docs/screenshots/lending.png)

![장비 대여·반납 시연](docs/videos/basic.gif)

[대여·반납 영상](docs/videos/basic.mp4) · [응답 유실 후 재시도 영상](docs/videos/lost-response-retry.mp4)

- 장비 검색, 상태 필터, 대여·반납, 장비별 이력 조회
- 다른 사용자가 먼저 대여한 경우 충돌을 알리고 최신 정보를 다시 조회
- 저장 요청의 응답이 끊기면 같은 요청으로 재시도하고, 앱을 다시 열어도 보관한 요청 복구
- API 연결이 끊겼을 때 이전 조회 결과 표시, 진단 ZIP에서 요청 본문·메모·검색어 제외
- 장비 10,000개와 이력 20,000건을 페이지 단위로 조회

## Windows에서 실행

Windows 전체 검증의 `wpf-demo-windows` 아티팩트에서 `wpf-demo-windows-demo.zip`을 꺼내 압축을 풉니다. PowerShell 창 하나에서 API를 실행하고, 새 창에서 WPF 앱을 실행합니다. [Windows x64 실행 파일과 검증 자료](https://github.com/GyutaeLee/wpf-demo/actions/runs/48906487873/artifacts/16586533225)

API:

```powershell
.\api\WpfDemo.Api.exe
```

WPF 앱:

```powershell
.\client\WpfDemo.exe
```

WPF 앱을 실행하려면 .NET Framework 4.8 이상이 필요합니다. 자세한 절차는 [테스트 안내](docs/testing.md)에 있습니다.

## 기술 구성

WPF 앱은 .NET Framework 4.8과 XAML, 직접 작성한 MVVM 구조로 만들었습니다. `StatusBadge`는 목록과 상세에서 쓰는 Custom Control입니다. 서버는 ASP.NET Core .NET 10 Minimal API이며 SQLite에 장비와 대여 이력을 저장합니다.

Windows 워크플로는 Actions에서 직접 실행합니다. 기존 장비 대여 기능은 .NET Framework 4.8 빌드, MSTest 56개와 여섯 UI 시나리오를 확인한 릴리스로도 실행할 수 있습니다. [기존 Windows 실행 기록](https://github.com/GyutaeLee/wpf-demo/actions/runs/37271558473) · [장비 대여 데모 Release](https://github.com/GyutaeLee/wpf-demo/releases/tag/v0.2.0)

설계와 범위는 [시나리오 문서](docs/scenarios.md), 실행 절차와 검증 범위는 [테스트 안내](docs/testing.md)에 정리했습니다. 실제 Windows에서 확인할 항목은 [수동 확인 목록](docs/manual-windows-check.md)을 참고하세요.
