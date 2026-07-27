# udonlint

UdonSharp 코드의 네트워킹·성능 안티패턴을 컴파일 전에 찾는 Roslyn syntax-only 정적 분석 CLI입니다. AI 코딩 게이트에 물리는 것이 1급 사용 시나리오라서, exit code와 JSON 출력이 처음부터 계약으로 고정되어 있습니다.

> 현재 버전: v0.0.1

설계의 단일 출처는 [SPEC.md](SPEC.md)입니다. 규칙의 근거, 억제 시맨틱, 명시적으로 안 하기로 한 것까지 모두 거기에 있습니다.

## 설치·실행

요구 사항은 .NET 8 SDK(런타임은 .NET 8/9/10 호환)입니다.

```text
git clone https://github.com/GrassHopper42/udonlint.git
cd udonlint
dotnet run --project src/udonlint -- --help
```

아직 dotnet tool/VPM 패키징 전이라 `dotnet run`으로 실행합니다(아래에서 `udonlint`는 `dotnet run --project src/udonlint --`의 축약입니다). 대상 프로젝트 루트(`.udonlint.json`이 있는 곳)에서 실행하거나, 파일을 직접 지정합니다.

```text
udonlint                          # .udonlint.json의 include 글롭 대상 검사
udonlint Assets/Scripts/Door.cs   # 파일 직접 지정 — 설정 파일 없이도 실행 가능
udonlint --format json --strict   # AI 게이트/CI용
```

## CLI

```text
udonlint [options] [files...]

  --format json|human     출력 형식(기본: human)
  --strict                warning도 실패로 처리
  --config <path>         설정 파일 경로(기본: ./.udonlint.json)
  --list-suppressions     모든 억제와 사유 출력
  --help                  도움말
  --version               버전
```

- `--format=json`, `--config=path` 같은 `=` 결합형도 지원하고, `--` 뒤의 인자는 전부 파일 경로로 취급합니다.
- `--format json`: stdout에는 JSON만 나옵니다(`schema_version: 1`, UTF-8). 진단마다 `rule_id`, `sub_pattern`, `severity`, `location`, `explanation`, `suggested_fix`, `fix_confidence(certain|suggestion)`가 담기고, 실행 오류는 최상위 `errors[{kind, message}]`로 분리됩니다. 파일 경로 → 라인 순 결정적 정렬이라 CI diff가 흔들리지 않습니다. `--list-suppressions --format json`은 `suppressions[{path, line, rule_ids, reason, valid}]`를 냅니다.
- `--strict`: 기본 실패 기준은 `error`입니다. `--strict`는 기준을 `warning`까지 내립니다.
- `--list-suppressions`: 커밋 전 "억제가 몇 개 늘었나" 감사용 조회입니다. 이 모드에서 진단은 exit code에 반영되지 않고 실행 오류(2/3)만 반영됩니다.

### Exit code — 게이트 계약

| code | 의미 |
| ---- | ------------------------------------------------------------------- |
| 0    | 클린 — 실패 기준 이상 이슈 없음 |
| 1    | 이슈 검출 |
| 2    | 설정/사용 오류 — 잘못된 설정 키, 글롭 0매치, 범위 밖 파일 지정 등 |
| 3    | 내부 오류 — 크래시, 파싱 불가 파일, 파일 읽기 실패, 없는 파일 직접 지정. "모르면 통과"가 아니라 "모르면 실패" |

우선순위는 3 > 2 > 1 > 0입니다. 훅에서 `dotnet` 부재 등 실행 자체가 실패한 경우도 게이트 실패로 다뤄야 합니다(SPEC 5절).

## 설정 — `.udonlint.json`

대상 프로젝트 루트에 둡니다. 경로 구분자는 `/`로 정규화됩니다.

```json
{
  "include": ["Assets/Scripts/**"],
  "exclude": ["**/Generated/**"],
  "rules": {
    "P001": { "enabled": false }
  }
}
```

- `include`(필수): 하나 이상의 글롭. `exclude`가 `include`를 이깁니다. 글롭은 설정 파일이 있는 디렉터리 기준이고 대소문자를 무시합니다.
- `rules`: 규칙별 on/off. 생략한 규칙은 기본 on입니다.
- 알 수 없는 키·규칙 ID·중복 키는 조용히 무시되지 않고 설정 오류(exit 2)입니다.
- 파일을 CLI 인자로 직접 지정하면 설정 파일 없이도 실행됩니다(규칙 전부 기본 on). 단, exclude에 걸리는 파일을 지정하면 exit 2입니다.

## 억제

```csharp
// udonlint: disable-next-line C001 -- 씬 로드 1회성 상태라 대역폭 무관
[UdonSynced] private string status;
```

- 대상은 바로 다음 **문장 또는 필드 선언**뿐입니다. 클래스·메서드 선언 전체나 블록은 억제할 수 없습니다(제어문은 본문 시작 전 헤더까지).
- 규칙 ID 명시 필수, 콤마로 다중 ID 허용(`disable-next-line C001, P001`). 전체 끄기 문법은 없습니다.
- 사유는 `--` 뒤에 씁니다. 사유 없는 억제는 작동하되 M001 경고가 남습니다.
- 알 수 없는 ID가 하나라도 있거나 대상이 없으면 지시문 전체 무효 + M002 경고입니다.

## 규칙

severity는 규칙이 아니라 하위 패턴 단위입니다 — 확신이 높을수록 error, 휴리스틱은 warning/info입니다.

| ID   | 하위 패턴 | severity | 내용 |
| ---- | ---------------------------------- | -------- | ------------------------------------------------------------------ |
| C001 | `continuous_synced_array_or_string` | error   | Continuous 모드에서 `[UdonSynced]` 배열/string — 직렬화 불가 |
| C001 | `disabled_mode_with_synced_field`   | error   | None/NoVariableSync 모드인데 `[UdonSynced]` 필드 존재 |
| C001 | `continuous_request_serialization`  | error   | Continuous 모드에서 `RequestSerialization()` 호출 — 의미 없음 |
| C001 | `implicit_sync_mode_with_synced_field` | warning | `[UdonSynced]`는 있는데 `UdonBehaviourSyncMode` 미지정 — 인스펙터 의존 |
| C001 | `continuous_sparse_updates`         | info    | Continuous synced 필드가 이벤트성 코드에서만 변경 — Manual 전환 제안 |
| P001 | `update_expensive_lookup`           | warning | Update/LateUpdate/FixedUpdate 안의 `GetComponent`/`Find`/`GetPlayerById` 호출 |
| M001 | `missing_suppression_reason`        | warning | 사유 없는 억제 — 억제는 적용되되 빚으로 기록 |
| M002 | `unknown_suppression_rule` / `suppression_without_target` | warning | 무효 억제 지시문 — 오타 ID 또는 대상 없음 |

C001은 파일 내 `partial` 클래스 조각을 병합해 판정하고, P001은 동일 파일에 정의된 사용자 메서드와 이름이 겹치면 침묵합니다("확신 없으면 침묵"). 알려진 한계는 [TODOS.md](TODOS.md)와 SPEC 13절에 있습니다.

## 개발

```text
dotnet test    # fixture 코퍼스 + Verify golden + CLI 계약 매트릭스, 90종
```

브랜치·커밋 규약은 [AGENTS.md](AGENTS.md), 변경 이력은 [CHANGELOG.md](CHANGELOG.md)를 보세요.
