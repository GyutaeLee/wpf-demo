# wpf-demo 작업 지침

## 브랜치

새 작업 브랜치는 `<유형>/<작업명>`으로 만든다. 작업명은 영문 소문자와 숫자를 쓰고 단어를 하이픈으로 구분한다. `codex/` 접두사는 사용하지 않는다.

| 유형 | 용도 | 예시 |
| --- | --- | --- |
| `feature/` | 기능 추가 | `feature/temperature-trend` |
| `fix/` | 버그 수정 | `fix/offline-status-badge` |
| `chore/` | 빌드, 의존성, CI 관리 | `chore/update-windows-runner` |
| `docs/` | 문서 변경 | `docs/windows-setup` |
| `refactor/` | 동작을 유지하는 구조 개선 | `refactor/pending-operations` |
| `test/` | 테스트 추가와 보완 | `test/retry-after-restart` |

## 코드

- C#, XAML, PowerShell은 공백 4칸으로 들여쓴다. 기존 파일에서 수정 범위 밖의 서식은 유지한다.
- C#은 여는 중괄호를 다음 줄에 둔다. 타입·메서드·속성은 `PascalCase`, 매개변수·지역 변수는 `camelCase`, 비공개 인스턴스 필드는 `_camelCase`로 작성한다.
- `src/WpfDemo.Client`와 클라이언트가 함께 컴파일하는 `src/Shared` 코드는 C# 7.3과 .NET Framework 4.8에서 동작해야 한다.
- XAML의 자동화 ID나 상태 문구를 바꾸면 [Windows UI 시나리오](scripts/Start-Demo.ps1)의 조회 조건과 기대값도 확인한다.
- 동작을 바꾸면 관련 MSTest를 추가하거나 갱신한다. [검증 가이드](docs/testing.md)에 따라 로직 테스트와 Windows UI 검증 결과를 구분해 기록한다.

## 커밋

- 한 커밋에는 한 가지 목적의 변경만 담는다.
- 제목은 기존 이력처럼 영문 명령형 동사로 시작하고, 변경 대상과 내용을 한 줄로 적는다. 끝에 마침표를 붙이지 않는다.
- 제목만으로 이유가 드러나지 않으면 빈 줄 뒤에 변경 이유와 검증 결과를 적는다.

예시 — `Expose offline equipment status to Windows UI Automation`
