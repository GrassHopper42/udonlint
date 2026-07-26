# udonlint — 설계 스펙

> UdonSharp 특화 안티패턴 정적 분석기. Elixir Credo의 정신(카테고리 체계, 우선순위, 설명 가능성, 설정 기반 규칙 제어)을 계승한다.
>
> 이 문서는 2026-07 설계 수다 세션의 결론을 얼려둔 것이다. 각 결정에는 근거를 함께 적어, 구현 세션에서 같은 논의를 반복하지 않게 한다.

## 1. 목적과 사용자

- **무엇**: VRChat/UdonSharp 프로젝트의 안티패턴을 잡는 정적 분석 CLI. 문법/구조 수준부터 도메인 특화(네트워킹, Udon VM 성능) 수준까지.
- **왜 이 도메인인가**: 범용 C# 린터(SonarQube, Roslynator)는 레드오션이고, UdonSharp 안티패턴(late joiner, manual sync 함정, ownership 레이스, Udon VM 호출 비용)은 문서만 산발적이고 도구가 전무한 빈 시장이다. 일부 규칙(P002)은 범용 통념("메서드로 추출해라")과 정반대라서 범용 도구로는 원리적으로 불가능하다.
- **사용자 둘**:
  1. **사람** — 커밋 전에 한 번씩 돌리는 개인 도구
  2. **AI (Claude/Codex)** — AI가 작성한 코드를 검증하는 게이트 (git 훅, 에이전트 훅)
- AI가 소비자이므로 경고는 단순 지적이 아니라 **교정 지시문**까지 포함해야 루프가 닫힌다 (`explanation` + `suggested_fix`).

## 2. 아키텍처

### 엔진: Roslyn syntax-only + 경량 프로젝트 인덱스

- **Microsoft.CodeAnalysis.CSharp로 syntax tree만 파싱.** Semantic model(컴파일 컨텍스트)은 쓰지 않는다.
- **근거**: Semantic은 Unity 프로젝트 로드(csproj 재생성, SDK 어셈블리 경로)에 묶여 에디터 밖 실행이 고통스럽다. UdonSharp는 "한 클래스 = 한 파일 = 한 UdonSharpBehaviour" 관례라 `[UdonSynced]` 선언과 사용처가 같은 파일에 있는 경우가 대부분 — syntax 레벨 + 파일 내 휴리스틱으로 도메인 규칙의 80%가 잡힌다.
- **경량 프로젝트 인덱스**: 파일 간 정보가 필요한 규칙(D001의 외부 참조 확인, P002의 "이 필드 타입이 프로젝트 내 UdonSharpBehaviour인가")을 위해, 전 파일의 심볼/접근 패턴을 가볍게 수집하는 인덱스를 만든다. Semantic model의 대체물.

### 형태: one-shot CLI, .NET 8 콘솔 앱 단일 프로젝트

- 실행 → 파싱 → 결과 출력 → 스스로 종료. 상주 데몬 아님.
- **netstandard2.0 제약 없음**: 코어가 Unity에 로드될 일이 없으므로(아래 4절) 최신 .NET/C#/Roslyn을 자유롭게 쓴다.
- 코어 라이브러리/CLI 분리는 v1에서는 하지 않는다. 필요해지면 쪼갠다.

## 3. 규칙

### 카테고리 접두사 ID 체계

`{카테고리 문자}{3자리 번호}` — 예: `C001`, `N001`. 짧은 코드는 grep/억제 주석용, 규칙 이름은 출력용.

| 접두사 | 카테고리 | 의미 |
|---|---|---|
| **C** | Correctness | 확정/유력 버그 |
| **N** | Network | 네트워크 대역폭 낭비 |
| **P** | Performance | 로컬 CPU/Udon VM 성능 |
| **D** | Design | 구조/설계 |
| **M** | Meta | 도구 자체의 규칙 |

**N을 P에서 분리한 것 자체가 도메인 주장이다** — VRChat에서 네트워크 비용과 로컬 CPU 비용은 완전히 다른 예산이다.

### MVP 규칙 7종

| ID | 규칙 | 검출 방법 / 비고 |
|---|---|---|
| **C001** | sync 모드 모순 패밀리 | `[UdonBehaviourSyncMode]` 속성과 synced 필드 선언 대조. 하위 패턴: ① synced 배열 + `Continuous` (배열 sync는 Manual 전용 — 확정 버그, 최고 심각도) ② `None`/`NoVariableSync` + `[UdonSynced]` 필드 (확정 모순) ③ `Continuous` + `RequestSerialization()` 호출 (무의미 — Manual 의도였을 확률) ④ 속성 없음 + synced 필드 (기본값 의존, 낮은 경고) ⑤ `Continuous`인데 synced 필드가 이벤트에서만 드물게 변경 (info 수준). 위쪽 절반은 순수 문법 대조라 오탐 제로 — 도구 신뢰 자본의 기반 |
| **C002** | Manual sync인데 `RequestSerialization()` 부재 | 파일 내 검색. 상태가 영원히 전송 안 되는 실버그 직결 |
| **N001** | synced 필드에 Update/루프/딜레이 재귀 내 대입 | 타이머 안티패턴. `Update()` 내 대입, `SendCustomEventDelayedSeconds` 재귀 루프 내 대입 검출. `Time.time`/`GetServerTimeInSeconds()`를 1회 기록하는 것은 정상 통과. 처방 계층: 일반 타이머 → 시작 신호만 sync 후 로컬 진행 / 정밀 타이머 → 서버 시간 기준점 sync |
| **P001** | Update 내 `GetComponent`/`Find`/`GetPlayerById` | 고전. 검출 쉽고 오탐 거의 없음 — 워밍업 규칙 |
| **P002** | Update 내 크로스-behaviour 호출 | Udon VM은 인라인 최적화가 없고 특히 다른 UdonBehaviour로의 호출이 비쌈 — 범용 린터의 "메서드 추출" 통념과 정반대인 도구의 존재 이유 규칙. 필드 타입명을 프로젝트 인덱스와 대조해 UdonSharpBehaviour 여부 판정. 이진 판정 대신 **비용 추정 점수** 지향(루프 내 여부 × 호출 수 → 심각도). 오탐 위험 최대 규칙이므로 억제 시스템과 세트로 운용 |
| **D001** | 외부 사용 없는 public 필드 | 프로젝트 인덱스에서 `식별자.필드명` 교차 참조. 미사용이면 "`[SerializeField] private`으로 바꿔라". **함정**: `GetProgramVariable("name")` 등 문자열 기반 접근은 정적 추적 불가 → 프로젝트 내 문자열 리터럴이 필드명과 일치하면 판정 보류. 기조: "확신 없으면 침묵" |
| **M001** | 사유 없는 억제 | 억제 주석에 `-- 사유`가 없으면 경고. 억제는 작동하되 빚으로 기록 |

### 규칙 소스

실전에서 밟은 지뢰 > 문서에서 베낀 규칙. N001(매 초 sync 타이머), P002(호출 비용)는 HeadmanGame 프로젝트 실전 경험에서 나옴. 이후 규칙도 같은 경로로 추가한다.

## 4. Unity/Roslyn 격리 (중요 결정)

**Roslyn은 Unity 프로세스에 절대 들어가지 않는다.**

- **근거**: UdonSharp 컴파일러 자체가 Roslyn(Microsoft.CodeAnalysis) 위에서 돈다. 다른 버전의 Roslyn DLL을 프로젝트에 동봉하면 어셈블리 버전 충돌로 **UdonSharp 컴파일을 깨뜨릴 수 있다** — 린트 도구가 프로젝트 최대의 안티패턴이 되는 최악의 실패 모드.
- **에디터 통합(Unity 안에서 실행되는 코드)은 v1에서 하지 않는다.** 사용자(사람=터미널, AI=훅)에게 에디터 통합의 가치가 유지 비용(프로세스 데드락/타임아웃/도메인 리로드 방어)을 정당화하지 못한다. Credo도 CLI가 본체고 에디터들이 알아서 감쌌다.
- 유일하게 에디터 고유 가치가 있는 기능은 `IVRCSDKBuildRequestedCallback`으로 C 카테고리 이슈 시 빌드/업로드 차단 — **v2+, 공개 배포 시점의 숙제**. 그때도 에디터 래퍼는 CLI를 자식 프로세스로 부르는 껍데기로 만들며, 다음 계약을 지킨다: `using`으로 Process 감싸기 / 결과는 stdout이 아니라 임시 파일로 (파이프 버퍼 데드락 원천 차단) / `WaitForExit(타임아웃)` 초과 시 `Kill` / 실행 중 도메인 리로드 억제.

## 5. 배포: VPM 패키지 (CLI만 담김)

**VPM 배포와 에디터 통합은 직교한다.** 배포는 VPM 관례를 따르되, 패키지 내용물은 CLI뿐이다.

```
Packages/dev.grasshopper.udonlint/   (VPM ID는 구현 시 확정)
├── package.json        # VPM 매니페스트
├── README.md
└── Tools~/
    └── udonlint.dll    # 빌드된 CLI + 의존성
```

- `Tools~/`는 Unity가 임포트 자체를 안 하므로 컴파일 영향/Roslyn 충돌/asmdef 전부 무관. Unity 입장에서 이 패키지는 존재하지 않는 것과 같다.
- **스탠드얼론 리포 대비 장점**: ① 경로 안정성 — 훅에서 `Packages/<id>/Tools~/udonlint.dll`이 어느 프로젝트든 동일 상대 경로 ② 프로젝트별 버전 고정 — AI 게이트 재현성 ③ 에디터 래퍼가 필요해지면 같은 패키지에 `Editor/`만 추가.
- 배포물은 소스가 아니라 **빌드된 DLL** (`dotnet udonlint.dll ...`) — `dotnet run`의 실행당 빌드 체크 수 초를 회피하고, 사용자 머신 빌드 실패 변수 제거. 릴리스는 vpm-package-template 관례(GitHub Pages 리스팅 index.json + Actions 릴리스 zip).
- 요구사항: .NET 8 런타임. 공개 배포 시 문턱이 되면 self-contained 실행 파일 동봉을 그때 검토.

## 6. 실행 범위 (opt-in, 안전장치)

**기본 자세는 opt-in — `include`에 명시한 경로만 검사한다.**

- **근거**: Unity 프로젝트는 `Assets/` 밑에 내 코드와 임포트한 서드파티 애셋이 뒤섞여 있다. opt-out(전체 스캔 + 제외)이면 애셋 임포트 시 제외 등록을 까먹는 순간 사고. 특히 AI 게이트에서는 **범위 밖 코드에 경고가 아예 안 나와야** 한다 — 경고가 나오면 AI가 서드파티 코드를 "고쳐버리는" 최악의 시나리오. "경고는 나오되 무시해"는 AI 상대로는 새는 추상화다.
- `include`가 비어 있으면: 스캔 0건 + "include가 비어 있음" 안내 출력 (조용한 0건 성공 금지 — 설정 실수를 영원히 모르게 됨).
- CLI 인자로 파일 직접 지정 시 설정보다 우선하되, exclude에 걸리는 파일이면 "이 파일은 범위 밖" 경고.
- **이층 범위 구조** (D001 오탐 방지에 필수):
  - `include` = **경고를 낼** 파일
  - 인덱싱 범위 = **참조를 찾아볼** 파일 (기본: Assets 전체 + Packages) — 내 public 필드를 서드파티 코드가 읽고 있을 수 있으므로 인덱스는 더 넓게 잡는다.

## 7. 억제 시스템

```csharp
// udonlint: disable-next-line P002 -- 라운드 매니저 호출은 프레임당 1회 보장됨
roundManager.Tick();
```

- **스코프는 `disable-next-line` 하나로 시작.** 파일/블록 단위는 억제가 대상보다 오래 살아남는 부패를 낳는다. 필요가 증명되면 추가.
- **규칙 ID 명시 필수.** 전체 끄기 문법은 제공하지 않는다.
- **사유는 `--` 뒤에.** 사유 없는 억제는 *작동하되* M001 경고 발생 — 억제 실패가 아니라 빚으로 기록. 규칙 체계가 자기 자신을 감시하는 재귀 구조.
- **AI 억제 남용 방지**: `--list-suppressions` 모드로 전체 억제를 사유와 함께 덤프 — 커밋 전 "억제가 몇 개 늘었나" 3초 검토용. ("이번 실행에서 새로 생긴 억제" diff 표시는 상태 저장이 필요하므로 v2.)

## 8. 출력

- **사람 모드 (기본)**: 컬러 콘솔, `파일:라인`, 한 줄 요약, 카테고리별 그룹핑, 요약 통계 (Credo 스타일).
- **AI 모드 (`--format json`)**: 이슈마다 `rule_id`, `severity`, `location`, `explanation`, `suggested_fix`. 설명은 곧 AI의 수정 프롬프트다 — 예: "N001: synced 변수를 Update에서 매 프레임 씀 → 변경 시점에만 쓰고 RequestSerialization 호출로 변경".
- **exit code**: 심각도 기반 — 세부 정책(C만 실패? N 포함?)은 구현 시 확정. `--strict` 옵션 고려.

## 9. 설정 — `.udonlint.json` (대상 프로젝트 루트)

```json
{
  "include": ["Assets/HeadmanGame/Scripts/**"],
  "exclude": ["**/Generated/**"],
  "rules": {
    "D001": { "enabled": true }
  }
}
```

- JSON, 평평한 구조. 규칙별 on/off, 임계값(God behaviour 줄 수, 호출 깊이 등), include/exclude 글롭. exclude가 include를 이긴다.

## 10. 미결 사항 (구현 시 결정)

- VPM 패키지 ID / 네임스페이스 확정
- exit code 세부 정책 (`--strict` 포함)
- P002 비용 점수 공식과 임계값
- D001 God behaviour 줄 수 등 기본 임계값
- 대상 프로젝트 훅 연결 방법 문서화 (git pre-commit, Claude Code 훅)

## 11. 명시적으로 안 하기로 한 것

| 안 하는 것 | 이유 |
|---|---|
| Semantic model | Unity 컴파일 컨텍스트 의존 → 에디터 밖 실행 불가. syntax + 인덱스로 충분 |
| Roslyn Analyzer / IDE 실시간 통합 | 사용 시나리오(커밋 전 + AI 게이트)에 불필요 |
| Unity 에디터 통합 (v1) | 가치 대비 유지 비용 초과. Roslyn 충돌 위험. v2+에서 CLI 껍데기 래퍼로 |
| `dotnet tool` 배포 | 생태계 이질적. VPM이 관례 |
| 상주 데몬 / watch 모드 | one-shot으로 충분. 프로세스 수명 관리 복잡도 회피 |
| 규칙명 생략한 전체 억제 | 무엇을 끄는지 모르는 억제는 사유가 있어도 무의미 |
| LLM 하이브리드 판정 | 결정론 깨짐. AI 게이트는 결정론적이어야 함 |
