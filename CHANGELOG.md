# Changelog

이 프로젝트의 주요 변경 사항을 기록한다. 형식은 [Keep a Changelog](https://keepachangelog.com/ko/1.1.0/)를 따른다.

## [0.0.1] - 2026-07-28

### Added

- UdonSharp 특화 안티패턴 정적 분석 CLI 첫 릴리스 — Roslyn syntax-only 파이프라인 (설정 로드 → 글롭 스캔 → 파싱 → 규칙 → 억제 → 결정적 정렬 → 출력)
- 규칙 3종: `C001` sync 모드 모순 패밀리(하위 패턴 5종, 파일 내 partial 병합 판정), `P001` 프레임 콜백 내 고비용 조회(동일 파일 수신자 타입 해석로 오탐 방지), `M001`/`M002` 억제 위생
- 억제 시스템: `// udonlint: disable-next-line <ID>[, <ID>] -- 사유` — 대상은 다음 문장·필드 선언으로 제한(제어문은 헤더까지), 소급·블록 억제 차단, 무효 지시문은 M002 경고
- AI 게이트 계약: exit code 4단(0 클린/1 검출/2 설정 오류/3 내부 오류, 우선순위 3>2>1>0), `--format json`(schema_version 1, stdout 순수성, UTF-8), `--strict`, `--list-suppressions`(감사 조회 — 진단은 exit에 미반영)
- 설정 `.udonlint.json`: include/exclude 글롭(경로 `/` 정규화), 규칙별 on/off, 미지 키 엄격 거부. 파일 직접 지정 시 설정 없이 실행 가능
- 테스트 86종: fixture 코퍼스(expect 마커) + Verify JSON golden + CLI 계약 매트릭스
- `.NET 9/10` 런타임 호환(`RollForward: LatestMajor`)
