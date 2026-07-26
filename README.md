# udonlint

UdonSharp 코드의 네트워킹·성능 안티패턴을 컴파일 전에 찾는 Roslyn syntax-only 정적 분석 CLI입니다.

> 현재 버전: v0.0.1 개발 중

## 개발

요구 사항은 .NET 8 SDK입니다.

```text
dotnet test
dotnet run --project src/udonlint -- --help
```

설계의 단일 출처는 [SPEC.md](SPEC.md)입니다.
