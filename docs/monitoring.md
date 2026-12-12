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
    A["편집한 ST 소스와 신호 연결"] --> B{"출력 연결과 사례 검증"}
    B -->|실패| A
    B -->|통과| C["검사한 조건으로 모니터 열기"]
    C --> D["HTTP로 전체 입력 조회"]
    D -->|성공| E["마지막 온도와 시각 표시 · 판정 보류"]
    E --> F["WebSocket에서 전체 입력 수신"]
    F -->|유효한 입력| G["WPF에서 ST 평가 · 그래프 갱신"]
    G -->|다음 입력| F
    D -->|오류| H["판정 보류 · 그래프 비우기"]
    F -->|중단 또는 오류| H
    H -->|2초 후 재시도| D
```

| 코드 | 맡은 일과 설계 이유 |
| --- | --- |
| [StEditorViewModel](../src/WpfDemo.Client/StructuredText/StEditorViewModel.cs) | 모든 사례가 통과하고 `room.warning` 출력이 연결돼야 모니터를 열 수 있습니다. 소스나 연결이 바뀌면 이전 검증 결과를 지웁니다. [ShowDialog](../src/WpfDemo.Client/StructuredText/StEditorWindow.xaml.cs)로 창을 열어 모니터를 닫을 때까지 편집을 막습니다. |
| [SimulatorSignals](../src/Shared/StructuredText/SimulatorSignals.cs) · [SimulatorStream](../src/WpfDemo.Api/SimulatorStream.cs) | 가상 입력만 생성합니다. 서버가 알림 기준을 갖지 않으므로 편집기와 모니터에 같은 [평가기](../src/Shared/StructuredText/StProject.cs)를 쓸 수 있습니다. |
| [HttpSimulatorApi](../src/WpfDemo.Client/StructuredText/HttpSimulatorApi.cs) · [SimulatorFeed](../src/WpfDemo.Client/Monitoring/SimulatorFeed.cs) | HTTP와 WebSocket에 같은 JSON 판독기를 사용합니다. 조각으로 도착한 메시지는 끝까지 모아 한 번에 검사합니다. |
| [MonitorViewModel](../src/WpfDemo.Client/Monitoring/MonitorViewModel.cs) | 입력 순서를 지키도록 한 번에 하나씩 읽습니다. 비동기 수신 후 WPF의 UI 스레드에서 상태를 바꾸고 `INotifyPropertyChanged`로 알립니다. 연결과 알림 전이는 창 없이 테스트할 수 있습니다. |
| [MonitorWindow.xaml](../src/WpfDemo.Client/Monitoring/MonitorWindow.xaml) · [코드 비하인드](../src/WpfDemo.Client/Monitoring/MonitorWindow.xaml.cs) | 창 크기와 표본 수에 맞춰 `Canvas` 위에 `Polyline`을 그립니다. 창을 닫으면 수신과 재시도 대기를 취소합니다. |

## HTTP와 WebSocket을 함께 쓰는 이유

편집기의 **가상 입력 가져오기**는 `GET /api/simulator/snapshot` 한 번으로 끝납니다. 모니터는 같은 요청으로 마지막 온도와 시각을 먼저 보여주고, `ws://127.0.0.1:5187/api/simulator/stream`에서 첫 유효한 입력이 와야 **실시간 수신**으로 바꿉니다. HTTP만 성공했다면 새로 조회한 온도를 볼 수 있어도 알림은 **판정 보류**입니다.

**WebSocket만으로도 시작할 수 있습니다.** 서버가 구독 직후 전체 값을 보내기 때문입니다. 여기서는 일회 조회 기능을 재사용하고, 조회 성공과 연속 수신을 화면에서 구별하려고 두 단계를 뒀습니다. 그 대가로 연결할 때마다 요청이 하나 늘고 HTTP 조회가 실패하면 구독도 시작하지 않습니다.

| 다른 선택지 | 이 예제에서의 판단 |
| --- | --- |
| 1초 간격 HTTP 폴링 | 두 값의 현재 상태만 필요하면 충분합니다. 이 프로젝트에서는 연결의 생성·종료와 수신 대기 취소를 WPF 창의 수명에 맞추는 과정도 다뤘습니다. |
| SSE | 서버에서 앱으로만 보내므로 적합합니다. 여기서는 .NET Framework의 `ClientWebSocket`으로 메시지 조각을 합치고 종료 신호를 처리했습니다. 클라이언트가 장비에 명령을 보내는 기능은 없습니다. |

**창 닫기와 연결 종료 검사는 구분됩니다.** WPF 창을 닫으면 취소를 요청하고 수신 작업이 끝날 때 소켓을 해제합니다. 종료 응답을 기다리지는 않습니다. [통합 테스트](../tests/WpfDemo.Tests/ApiIntegrationTests.cs)의 `SimulatorStreamDeliversCompleteInputsAndAcknowledgesClose`에서는 테스트 클라이언트가 직접 `CloseAsync`를 호출해 서버의 정상 종료 응답을 확인합니다.

### 입력이 늦거나 끊기면

HTTP와 WebSocket 모두 UTC 수집 시각인 `capturedAtUtc`와 `inputs`를 전달합니다. 입력은 `room.temperature`(INT)와 `room.enabled`(BOOL)입니다. 서버는 연결 직후부터 약 1초마다 두 값을 함께 보냅니다. 변경분만 보내면 초기 조회와 구독 사이의 변화가 빠질 수 있어 매번 전체 값을 보냅니다. 중간에 지나간 상태를 복원하지는 않습니다.

- **수신 검사** — 로컬 HTTP 주소만 허용합니다. HTTP 응답과 WebSocket 메시지는 각각 최대 16 KiB입니다. 신호 누락·중복·타입 오류를 거부합니다. 브라우저의 `Origin` 헤더가 있는 구독은 거부하고, 구독자가 데이터를 보내면 연결을 닫습니다.
- **시간 검사** — 같은 PC에서 동작하므로 수집 시각과 수신 시각의 차이가 5초를 넘거나 수집 시각이 역행하면 값을 버립니다. 실시간 수신 중 같은 시각의 반복과 그래프 범위인 29~31°C 밖의 값도 거부합니다.
- **연결 중단** — 연결 실패, 잘못된 입력, 수신 제한 시간 5초 초과 시 그래프를 지우고 마지막 온도와 시각을 남깁니다. 2초 뒤 HTTP 조회부터 다시 시도합니다. HTTP만 성공하면 마지막 조회값은 갱신되지만 판정은 보류합니다.
- **재연결** — 새 연결의 첫 판정은 초기값으로 기록합니다. 끊긴 동안 알림이 해제됐다고 추정하지 않습니다. 그래프는 최근 30개 표본, 이벤트는 연결 변화와 초기 판정·알림 변화 최근 100건을 창이 열린 동안 보관합니다.

### 이 설계가 전제하는 입력 속도

약 1초에 한 번, 같은 PC에서 두 값을 받는 예제입니다. 수신 제한 5초와 수집 시각 차이 5초는 서로 다른 검사입니다. 앞의 검사는 한 메시지가 제때 완성되지 않는 상황을, 뒤의 검사는 도착한 메시지 자체가 오래됐거나 미래 시각인 상황을 다룹니다. 두 값 모두 이 시뮬레이터에 맞춘 설정입니다.

현재는 WebSocket 입력을 받을 때마다 UI 스레드에서 평가하고 그래프를 다시 그립니다. 그래프의 가로축은 표본 순서이며 실제 경과 시간과 정확히 비례하지 않습니다. 초당 수백 건을 처리해야 한다면 수신·평가와 화면 갱신을 분리하고, 짧은 알림을 놓치지 않도록 어떤 이벤트를 보존할지 먼저 정해야 합니다. 고속 수신 성능은 측정하지 않았습니다.

## 검증 범위

Windows 캡처에서 같은 장애가 어떻게 표시되는지 시간순으로 확인할 수 있습니다. 아래 시각은 해당 실행에서 화면에 표시된 값입니다.

| 시각 | 화면에서 확인한 동작 |
| --- | --- |
| 14:43:05 | [30°C 알림 발생](screenshots/monitor-alarm.png) 직후 API를 중지하자 14:43:06에 [마지막 조회 30°C와 판정 보류](screenshots/monitor-offline.png)가 표시됐습니다. |
| 14:43:08 | [재연결 이력](screenshots/monitor-restored.png)에 **재연결 완료**와 **초기 판정 · 알림**이 기록됐습니다. |
| 14:43:15 | 같은 화면에서 31°C에 온도 확인이 중지되면서 **알림 해제**가 기록됐습니다. |

| 확인하려는 질문 | 확인 방법 |
| --- | --- |
| 화면은 실제로 복구됐나? | [Windows 자동화](../scripts/Start-Demo.ps1)의 `Invoke-Monitor`가 API 프로세스를 중단·재시작하고 연결과 판정 문구를 검사합니다. 그래프 모양과 이력 시각은 위 캡처에서 확인합니다. [자동 검사 결과](evidence/monitor.json) |
| 서버가 알림 결과까지 정하나? | [화면 상태 테스트](../tests/WpfDemo.Tests/MonitoringTests.cs)의 `EditingInvalidatesVerificationAndTheMonitorUsesTheTestedRule`은 조건과 기대값을 함께 바꾼 프로젝트를 준비합니다. 같은 31°C 입력에서 두 모니터가 서로 다른 판정을 내리는지 검사합니다. |
| 지연·중복 입력이나 공백이 생기면? | 같은 테스트 파일에서 시각을 직접 지정해 유효하지 않은 입력이 이전 온도를 덮어쓰는지, 끊긴 동안의 변화를 알림 해제로 기록하는지 확인합니다. |
| 읽기 전용과 메시지 제한은 어떻게 확인했나? | [API 통합 테스트](../tests/WpfDemo.Tests/ApiIntegrationTests.cs)에서 구독자 송신 시 서버가 연결을 닫는지와 수신 버퍼보다 큰 메시지를 클라이언트가 거부하는지 확인합니다. |

[직접 확인하기](manual-windows-check.md#가상-장비-모니터)

로컬 학습용 시뮬레이터입니다. WebSocket은 읽기 전용이며 사용자 인증이나 원격 배포를 다루지 않습니다. 각 입력은 새로 초기화한 ST 함수 블록으로 한 번 평가합니다. 실제 센서·PLC 연동, 산업용 프로토콜, 정해진 주기의 실행 보장은 검증 범위 밖입니다.
