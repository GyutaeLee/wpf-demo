# Structured Text 프로젝트 편집기

앱 상단에서 **제어 프로젝트 → 저장된 사례 실행**을 선택합니다. 가상 장비 값으로 한 번만 확인하려면 로컬 API를 실행한 뒤 **가상 입력 가져오기 → 스냅샷 실행**을 선택합니다.

실내 온도 예제에는 경계 미만·도달·초과와 확인 비활성 사례가 있습니다. 모두 통과하면 **실시간 모니터**에서 같은 조건을 연속 입력에 적용할 수 있습니다. 소스나 신호 연결을 바꾸면 저장한 사례를 다시 실행해야 합니다. [가상 장비 모니터의 구조와 연결 복구](monitoring.md)

저장한 파일은 **프로젝트 열기**에서 선택하거나 Windows에서 실행 파일에 경로를 넘겨 바로 열 수 있습니다. `.\client\WpfDemo.exe ".\room-controller.stproj"`

## 왜 조건을 텍스트로 편집하나요?

온도 기준 하나만 바꾼다면 숫자 입력란이 더 간단합니다. 이 편집기에서 다루는 문제는 사용자가 비교식과 논리 조건을 바꿨을 때 **어떤 오류를 어디서 알려줄지**입니다. 작은 함수 블록 하나로 선언, 타입 검사, 신호 연결과 결과 비교를 모두 확인할 수 있어 ST의 일부를 선택했습니다.

| 예제에서 바꾼 내용 | 발견하는 단계 | 화면에서 확인할 결과 |
| --- | --- | --- |
| `RoomTempC >= 30`을 `Enabled >= 30`으로 변경 | [소스 검사](../src/Shared/StructuredText/StCompiler.cs) | BOOL과 INT 비교 오류를 선택하면 연산자로 이동합니다. |
| 온도 입력에 존재하지 않는 ST 변수 이름 연결 | [신호 연결 검사](../src/Shared/StructuredText/StProject.cs) | 연결 오류를 표시하고 사례 실행을 막습니다. |
| `>= 30`을 `= 30`으로 변경 | [사례 실행과 기대값 비교](../src/WpfDemo.Client/StructuredText/StEditorViewModel.cs) | 문법과 타입은 맞지만 31°C에서 확인이 켜진 사례가 실패합니다. |

저장된 사례를 모두 통과해도 다루지 않은 입력의 동작까지 보장할 수는 없습니다. [사례를 추가한 변경](https://github.com/GyutaeLee/wpf-demo/commit/fd8f6c384b855b869551837465c2435a1e872878)과 [경계 초과 실패 화면](screenshots/structured-text-above-threshold.png)을 비교해 보세요.

## 소스, 프로젝트, 가상 장비

- [Cooling.st](../examples/room-controller/Cooling.st)의 선언이 ST 변수의 이름, 방향, 타입을 결정합니다. [project.json](../examples/room-controller/project.json)은 버전, 소스 파일 이름, 가상 신호 연결, 테스트 입력과 기대 출력을 보관합니다. 앱이 저장하는 `.stproj`는 JSON과 ST 소스를 함께 담는 ZIP입니다. 임시 패키지를 완성한 뒤 한 번에 교체합니다. 같은 프로젝트를 연 편집기에서 먼저 저장한 경우, 나중에 저장하려는 편집기는 파일 변경을 알리고 현재 편집 내용을 보존합니다. **다른 이름으로 저장**으로 사본을 남길 수 있습니다.
- [ST 검사기](../src/Shared/StructuredText/StCompiler.cs)는 구문과 변수 참조, 타입을 검사하고 첫 소스 오류의 범위를 반환합니다. 소스가 유효하면 [프로젝트 검사](../src/Shared/StructuredText/StProject.cs)가 연결된 변수의 존재 여부, 입출력 방향, 타입, 중복을 확인합니다. 변수 이름을 변경해 끊어진 연결은 가상 I/O 표에서 고칠 수 있습니다.
- 저장된 사례와 가상 장비 입력은 같은 평가기를 사용합니다. 각 사례에서 입출력 값을 새로 초기화하고 입력을 넣은 뒤 한 번 실행합니다. 평가기에는 기대값을 전달하지 않습니다. 저장된 사례는 계산이 끝난 뒤 기대값을 비교합니다.
- 로컬 API의 `GET /api/simulator/snapshot`은 UTC 수집 시각과 타입이 있는 신호 값을 반환합니다. 가상 온도는 서버 시각에 따라 29, 30, 31도 사이에서 바뀝니다. 연결 실패나 신호 누락·중복·타입 오류가 있으면 스냅샷 실행을 막고 재시도 안내를 표시합니다. 앱은 저장된 사례로 계속 평가할 수 있습니다.

가상 입력 조회는 로컬 HTTP 주소만 사용하며 프록시와 리디렉션을 사용하지 않습니다. 제한 시간은 5초, 응답 버퍼는 16 KiB입니다. 진단 ZIP의 서버 요청 기록에는 스냅샷 경로, 상태 코드, 소요 시간이 포함됩니다.

## 지원하는 ST 범위

하나의 `FUNCTION_BLOCK`과 `VAR_INPUT`·`VAR_OUTPUT` 선언을 지원합니다. 변수 타입은 16비트 부호 있는 정수 `INT`와 `BOOL`입니다. 이름과 키워드는 대소문자를 구분하지 않습니다. 문장은 출력 변수에 대한 `:=` 대입과 `IF … THEN … [ELSE …] END_IF;`를 지원합니다. 식에는 괄호, 리터럴, 변수 참조, `=`·`<>`·`<`·`<=`·`>`·`>=`, `NOT`·`AND`·`OR`를 쓸 수 있습니다. 소스 길이는 65,536자, 중첩은 64단계 미만으로 제한합니다.

괄호와 `NOT`을 먼저 처리하고, 관계 비교, 동등 비교, `AND`, `OR` 순으로 묶습니다. 괄호 안팎의 각 우선순위 단계에서 관계 비교와 동등 비교는 각각 한 번 지원합니다. [ST 연산자 우선순위 참고](https://content.helpme-codesys.com/en/CODESYS%20Development%20System/_cds_st_expressions.html)

저장 형식의 크기 제한은 JSON과 ST 파일 각각 256 KiB, `.stproj` 패키지 전체 576 KiB입니다.

검증 범위는 이 문법을 사용하는 개인 학습용 편집기와 가상 입출력의 1회 평가입니다. 실제 PLC 실행, 주기 및 상태 유지, 산업용 프로토콜 구현과 표준 적합성 검증은 별도 범위입니다. [IEC 61131-3 공개 설명](https://webstore.iec.ch/en/publication/68533)

## 확인 방법

- [단위 및 화면 상태 테스트](../tests/WpfDemo.Tests/StructuredTextTests.cs)는 경계값에서의 계산값, 구문·참조·타입 진단 위치, 끊어진 신호 연결의 수정, 프로젝트 재열기, API 실패와 재시도를 확인합니다.
- [API 통합 테스트](../tests/WpfDemo.Tests/ApiIntegrationTests.cs)는 실제 로컬 API 계약을 편집기의 HTTP 클라이언트로 읽습니다.
- Windows용 빌드로 `pwsh -File scripts/Start-Demo.ps1 -Scenario StructuredText`를 실행하면 사례 통과 수의 변화, 진단 선택 후 소스 편집기로의 포커스 복귀, 저장·재열기, API 중단 중 로컬 평가와 재연결 후 스냅샷 평가를 자동 확인합니다. 비교 연산자 `>=`의 선택 범위는 [화면 캡처](screenshots/structured-text-diagnostic.png)에서 확인할 수 있습니다. 재열기는 WPF 창에서 저장한 `.stproj`를 새 앱 프로세스의 인자로 전달해 검사합니다. [Windows 검증 결과](../README.md#windows-검증)
