# wpf-demo

C#과 WPF로 만든 Windows 앱입니다. 가상 장비의 온도 알림 조건을 편집하고 실시간으로 확인합니다.<br>
별도 예제에서는 장비 대여·반납 중 응답이 끊겼을 때의 복구 과정을 볼 수 있습니다.

`.NET Framework 4.8` · `MVVM` · `ASP.NET Core` · `WebSocket` · `SQLite`

[Windows에서 실행](#windows에서-실행) · [검증 결과](#windows-검증)

## 가상 장비 모니터

연결이 끊기면 마지막 온도와 시각을 남기고 **알림 판정을 보류**합니다.<br>
다시 연결되면 새로 받은 값부터 그래프를 그립니다.

![온도 알림 해제, 발생, 통신 중단, 재연결 순서로 본 Windows 화면](docs/videos/monitor-recovery.gif)

[수신과 재연결 처리](docs/monitoring.md) · [ViewModel](src/WpfDemo.Client/Monitoring/MonitorViewModel.cs)

## Structured Text 편집기

알림 조건을 바꾸면 **저장된 사례를 모두 통과해야** 실시간 모니터를 열 수 있습니다.<br>
검증에 실패한 행에는 기대값과 실제 계산값이 나란히 표시됩니다.

![조건 편집 전후의 사례 실행 결과와 복구 과정](docs/videos/structured-text-boundary.gif)

[지원 문법과 예제](docs/structured-text.md) · [타입 오류 화면](docs/screenshots/structured-text-diagnostic.png)

## 장비 대여·반납

서버가 대여를 저장한 뒤 응답이 끊기면 같은 작업 ID로 재시도합니다.<br>
Windows 테스트에서 요청을 2회 보냈지만 **대여 이력은 1건**만 남았습니다.

[복구 전후 화면](docs/scenarios.md#대여-복구-화면) · [실행 기록](docs/evidence/lost-response.json)

## Windows 검증

[WPF 빌드 · MSTest 92개 · UI 시나리오 8개 통과](https://github.com/GyutaeLee/wpf-demo/actions/runs/48986372945) · [검증 범위](docs/testing.md)

## Windows에서 실행

[Windows x64 다운로드 (ZIP)](https://github.com/GyutaeLee/wpf-demo/releases/download/v0.3.0/wpf-demo-windows-demo.zip) · [v0.3.0 릴리스 노트](https://github.com/GyutaeLee/wpf-demo/releases/tag/v0.3.0) · [실행 방법](docs/testing.md#windows에서-앱-실행)

로컬 API와 가상 신호를 사용합니다. 실제 PLC 제어와 산업용 프로토콜은 지원하지 않습니다.
