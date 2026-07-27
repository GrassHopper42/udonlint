# TODO

## P2 백로그

- ownership 미확인 synced 쓰기 규칙(차기 규칙 최우선 후보)
- C001 하위 패턴 subcode 승격(C001-1 등)
- D001 문자열 대조를 씬·에셋 YAML로 확장(v0.1)
- baseline(기존 부채) 처리
- P002 비용 점수에 인자 수 반영
- `--list-suppressions`의 "새 억제 diff" 표시(v2)
- VPM 패키징+릴리스 파이프라인(v0.0.2)
- `#if` 전처리 조건부 분기 분석 — 현재는 심볼 미정의 파싱이라 비활성 분기 안 위반은 미탐(SPEC 13절 명시 한계). 심볼 집합을 임의 정의하면 반대 분기 오탐 위험이 있어 보류. 수요가 확인되면 UNITY_*/COMPILER_UDONSHARP 대표 심볼 정의 파싱 검토
