# 가상 장비 모니터

**31°C가 그대로인데 알림이 꺼지는 이유**를 화면과 코드에서 따라가 볼 수 있습니다. 예제는 온도가 30°C 이상이고 온도 확인을 사용할 때만 알림을 켭니다. API가 두 입력을 보내고 WPF 앱이 사용자가 작성한 식을 계산합니다.

[Windows에서 실행](../README.md#windows에서-실행) · [예제 조건](../examples/room-controller/Cooling.st) · [입력과 기대값](../examples/room-controller/project.json)

## 같은 온도에서 두 결과 비교하기

1. **제어 프로젝트 → 저장된 사례 실행**을 선택합니다. 예제의 네 사례가 통과하면 **실시간 모니터**를 엽니다.
2. **온도 확인**이 사용에서 중지로 바뀔 때 온도와 알림을 비교합니다. 이벤트 이력에서 **알림**을 선택하면 연결 기록을 제외하고 볼 수 있습니다.
3. 편집기로 돌아가 `>= 30`을 `= 30`으로 바꾸고 사례를 실행합니다. **경계 초과**만 실패합니다. `> 30`으로 바꾸면 **경계 도달**만 실패합니다.

| 예제 사례 | 온도 | 확인 | 기대하는 알림 |
| --- | --- | --- | --- |
| 경계 미만 | 29°C | 사용 | 꺼짐 |
| 경계 도달 | 30°C | 사용 | 켜짐 |
| 경계 초과 | 31°C | 사용 | 켜짐 |
| 확인 비활성 | 31°C | 중지 | 꺼짐 |

가상 장비는 UTC 시각을 기준으로 위 네 조합을 5초씩 반복합니다. 창을 여는 시점에 따라 처음 보이는 조합은 달라집니다. 사례 통과는 프로젝트에 저장한 입력과 기대값에 한정됩니다.

## 편집한 조건이 화면에 반영되는 경로

```mermaid
flowchart TD
    File[".stproj 또는 예제"] --> Editor["ST 편집기"]
    Editor --> Cases{"신호 연결 유효 · 저장된 사례 통과"}
    Cases -->|실패| Editor
    Cases -->|통과| Rule["검사한 ST 프로그램과 신호 연결"]
    API["로컬 API"] -->|HTTP 초기 조회| Last["마지막 온도와 시각"]
    Last -->|구독 시작| Feed["SimulatorFeed"]
    API -->|WebSocket 전체 입력| Feed
    Feed -->|유효한 입력| VM["MonitorViewModel"]
    Rule --> VM
    VM --> View["XAML 바인딩과 온도 그래프"]
    Feed -->|수신 실패| Pause["판정 보류"]
    Pause -->|2초 후 다시 조회| API
```

| 코드 | 맡은 일과 설계 이유 |
| --- | --- |
| [StEditorViewModel](../src/WpfDemo.Client/StructuredText/StEditorViewModel.cs) | 모든 사례가 통과하고 `room.warning` 출력이 연결돼야 모니터를 열 수 있습니다. 소스나 연결이 바뀌면 이전 검증 결과를 지웁니다. 모니터를 여는 동안에는 편집을 막습니다. |
| [SimulatorSignals](../src/Shared/StructuredText/SimulatorSignals.cs) · [SimulatorStream](../src/WpfDemo.Api/SimulatorStream.cs) | 가상 입력만 생성합니다. 서버가 알림 기준을 갖지 않으므로 편집기와 모니터에 같은 [평가기](../src/Shared/StructuredText/StProject.cs)를 쓸 수 있습니다. |
| [HttpSimulatorApi](../src/WpfDemo.Client/StructuredText/HttpSimulatorApi.cs) · [SimulatorFeed](../src/WpfDemo.Client/Monitoring/SimulatorFeed.cs) | HTTP와 WebSocket에 같은 JSON 판독기를 사용합니다. 조각으로 도착한 메시지는 끝까지 모아 한 번에 검사합니다. |
| [MonitorViewModel](../src/WpfDemo.Client/Monitoring/MonitorViewModel.cs) | 입력 순서를 지키도록 한 번에 하나씩 읽습니다. 비동기 수신 후 WPF의 UI 스레드에서 상태를 바꾸고 `INotifyPropertyChanged`로 알립니다. 연결과 알림 전이는 창 없이 테스트할 수 있습니다. |
| [MonitorWindow.xaml](../src/WpfDemo.Client/Monitoring/MonitorWindow.xaml) · [코드 비하인드](../src/WpfDemo.Client/Monitoring/MonitorWindow.xaml.cs) | 창 크기와 표본 수에 맞춰 `Canvas` 위에 `Polyline`을 그립니다. 창을 닫으면 수신과 재시도 대기를 취소합니다. |

## HTTP와 WebSocket을 함께 쓰는 이유

편집기에서 이미 쓰는 `GET /api/simulator/snapshot`으로 마지막 값을 먼저 표시합니다. 이때 알림은 **판정 보류**입니다. `ws://127.0.0.1:5187/api/simulator/stream`에서 첫 전체 입력을 받아야 **실시간 수신**으로 바뀝니다.

두 경로 모두 UTC 수집 시각인 `capturedAtUtc`와 `inputs`를 전달합니다. 입력은 `room.temperature`(INT)와 `room.enabled`(BOOL)입니다. 서버는 연결 직후부터 약 1초마다 두 값을 함께 보냅니다. 변경분만 보내면 초기 조회와 구독 사이의 변화가 빠질 수 있어 매번 전체 값을 보냅니다. 중간에 지나간 상태를 복원하지는 않습니다.

- **수신 검사** — 로컬 HTTP 주소만 허용합니다. HTTP 응답과 WebSocket 메시지는 각각 최대 16 KiB입니다. 신호 누락·중복·타입 오류를 거부합니다. 브라우저의 `Origin` 헤더가 있는 구독은 거부하고, 구독자가 데이터를 보내면 연결을 닫습니다.
- **시간 검사** — 같은 PC에서 동작하므로 수집 시각과 수신 시각의 차이가 5초를 넘거나 수집 시각이 역행하면 값을 버립니다. 실시간 수신 중 같은 시각의 반복과 그래프 범위인 29~31°C 밖의 값도 거부합니다.
- **연결 중단** — 연결 실패, 잘못된 입력, 수신 제한 시간 5초 초과 시 그래프를 지우고 마지막 온도와 시각을 남깁니다. 2초 뒤 HTTP 조회부터 다시 시도합니다. HTTP만 성공하면 마지막 조회값은 갱신되지만 판정은 보류합니다.
- **재연결** — 새 연결의 첫 판정은 초기값으로 기록합니다. 끊긴 동안 알림이 해제됐다고 추정하지 않습니다. 그래프는 최근 30개 표본, 이벤트는 연결 변화와 초기 판정·알림 변화 최근 100건을 창이 열린 동안 보관합니다.

## 검증 범위

Windows 캡처에서 같은 장애가 어떻게 표시되는지 시간순으로 확인할 수 있습니다. 아래 시각은 해당 실행에서 화면에 표시된 값입니다.

| 시각 | 화면에서 확인한 동작 |
| --- | --- |
| 13:45:25 | [30°C 알림 발생](screenshots/monitor-alarm.png) 직후 API를 중지하자 [마지막 조회 30°C와 판정 보류](screenshots/monitor-offline.png)가 표시됐습니다. |
| 13:45:27 | [재연결 이력](screenshots/monitor-restored.png)에 **재연결 완료**와 **초기 판정 · 알림**이 기록됐습니다. |
| 13:45:35 | 같은 화면에서 31°C에 온도 확인이 중지되면서 **알림 해제**가 기록됐습니다. |

[화면 상태 테스트](../tests/WpfDemo.Tests/MonitoringTests.cs)는 조건 변경, 지연된 값, 중복 시각, 보관 한도와 재연결 전후의 판정을 확인합니다. [API 통합 테스트](../tests/WpfDemo.Tests/ApiIntegrationTests.cs)는 구독, 연속 수신, 종료와 크기 제한을 확인합니다. [Windows 자동화](../scripts/Start-Demo.ps1)는 실제 API 프로세스를 중지하고 다시 실행합니다. [실행 결과](evidence/monitor.json) · [직접 확인하기](manual-windows-check.md#가상-장비-모니터)

로컬 학습용 시뮬레이터입니다. WebSocket은 읽기 전용이며 사용자 인증이나 원격 배포를 다루지 않습니다. 각 입력은 새로 초기화한 ST 함수 블록으로 한 번 평가합니다. 실제 센서·PLC 연동, 산업용 프로토콜, 정해진 주기의 실행 보장은 검증 범위 밖입니다.
