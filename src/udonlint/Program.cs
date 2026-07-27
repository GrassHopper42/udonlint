using UdonLint.Output;
using UdonLint.Pipeline;

try
{
    Console.OutputEncoding = System.Text.Encoding.UTF8;
}
catch (Exception exception) when (exception is IOException or System.Security.SecurityException)
{
    // 콘솔이 없는 호스트에서는 인코딩 설정이 실패할 수 있다 — 출력 자체는 가능하므로 계속한다.
}
return ProgramEntry.Run(args, Console.Out, Console.Error);

public enum OutputFormat { Human, Json }

public sealed record CliOptions(
    OutputFormat Format,
    bool Strict,
    string? ConfigPath,
    bool ListSuppressions,
    bool Help,
    bool Version,
    IReadOnlyList<string> Files);

public static class ProgramEntry
{
    private const string ToolVersion = "0.0.1";

    public static int Run(
        string[] args,
        TextWriter standardOutput,
        TextWriter standardError,
        string? workingDirectory = null)
    {
        // 이 메서드 밖으로 예외가 나가면 exit code가 런타임 기본값이 되어
        // "내부 오류 = exit 3" 계약이 깨진다. 어떤 실패도 3으로 수렴시킨다.
        try
        {
            ArgumentNullException.ThrowIfNull(args);
            ArgumentNullException.ThrowIfNull(standardOutput);
            ArgumentNullException.ThrowIfNull(standardError);
            workingDirectory ??= Directory.GetCurrentDirectory();

            var parse = ParseArguments(args);
            if (parse.Options?.Help is true)
            {
                WriteHelp(standardOutput);
                return 0;
            }
            if (parse.Options?.Version is true)
            {
                standardOutput.WriteLine(ToolVersion);
                return 0;
            }

            var options = parse.Options ?? RequestedOutputOptions(args);
            var result = parse.Error is null
                ? new LintRunner().Run(new LintRequest(workingDirectory, options.ConfigPath, options.Files))
                : new LintResult([], [new ConfigError(parse.Error)], []);

            var output = options.ListSuppressions
                ? options.Format == OutputFormat.Json ? JsonFormatter.FormatSuppressions(result) : HumanFormatter.FormatSuppressions(result)
                : options.Format == OutputFormat.Json ? JsonFormatter.Format(result) : HumanFormatter.Format(result, ReferenceEquals(standardOutput, Console.Out) && !Console.IsOutputRedirected);
            standardOutput.Write(output);
            return options.ListSuppressions
                ? ErrorsOnlyExitCode(result)
                : ToExitCode(result, options.Strict ? DiagnosticSeverity.Warning : DiagnosticSeverity.Error);
        }
        catch (Exception exception)
        {
            try
            {
                standardError.WriteLine($"내부 오류: {exception.Message}");
            }
            catch
            {
                // stderr조차 닫힌 경우(broken pipe) — exit code만이 남은 계약이다.
            }
            return 3;
        }
    }

    public static int ToExitCode(LintResult result, DiagnosticSeverity threshold)
    {
        ArgumentNullException.ThrowIfNull(result);
        if (result.Errors.Any(error => error is InternalError or FileError)) return 3;
        if (result.Errors.Any(error => error is ConfigError)) return 2;
        return result.Diagnostics.Any(diagnostic => diagnostic.Severity >= threshold) ? 1 : 0;
    }

    // --list-suppressions는 감사용 조회다 — 숨겨진 진단으로 exit 1을 내면
    // "빈 출력인데 실패"라는 설명 불가 상태가 되므로 오류만 exit에 반영한다.
    private static int ErrorsOnlyExitCode(LintResult result)
    {
        if (result.Errors.Any(error => error is InternalError or FileError)) return 3;
        if (result.Errors.Any(error => error is ConfigError)) return 2;
        return 0;
    }

    // 인자 파싱이 오류로 중단되면 그 뒤의 --format json이나 --list-suppressions를 못 본다.
    // 게이트 훅은 항상 JSON을 기대하므로, 오류 응답의 출력 형식·서브모드는 전체 인자를
    // 실제 파서와 같은 규칙(값 소비, 마지막 값 우선, -- 종결)으로 관용 스캔해 결정한다.
    private static CliOptions RequestedOutputOptions(string[] args)
    {
        var format = OutputFormat.Human;
        var listSuppressions = false;
        for (var index = 0; index < args.Length; index++)
        {
            var argument = args[index];
            if (argument == "--") break;
            if (argument == "--list-suppressions") { listSuppressions = true; continue; }
            // 실제 파서와 동일하게, -로 시작하는 다음 인자는 값으로 삼키지 않는다.
            if (argument == "--config")
            {
                if (index + 1 < args.Length && !args[index + 1].StartsWith('-')) index++;
                continue;
            }
            string? value = null;
            if (argument == "--format" && index + 1 < args.Length && !args[index + 1].StartsWith('-')) value = args[++index];
            else if (argument.StartsWith("--format=", StringComparison.Ordinal)) value = argument["--format=".Length..];
            if (value == "json") format = OutputFormat.Json;
            else if (value == "human") format = OutputFormat.Human;
        }
        return new CliOptions(format, false, null, listSuppressions, false, false, []);
    }

    public static (CliOptions? Options, string? Error) ParseArguments(string[] args)
    {
        var format = OutputFormat.Human;
        var strict = false;
        string? configPath = null;
        var listSuppressions = false;
        var files = new List<string>();
        var positionalOnly = false;

        (CliOptions? Options, string? Error) Fail(string message) => (null, message);

        for (var index = 0; index < args.Length; index++)
        {
            var argument = args[index];
            if (positionalOnly) { files.Add(argument); continue; }
            if (argument == "--") { positionalOnly = true; continue; }
            if (argument == "--help") return (new CliOptions(format, strict, configPath, listSuppressions, true, false, files), null);
            if (argument == "--version") return (new CliOptions(format, strict, configPath, listSuppressions, false, true, files), null);
            if (argument == "--strict") { strict = true; continue; }
            if (argument == "--list-suppressions") { listSuppressions = true; continue; }

            if (argument == "--format" || argument.StartsWith("--format=", StringComparison.Ordinal))
            {
                string? value;
                if (argument == "--format")
                {
                    if (++index >= args.Length || args[index].StartsWith('-')) return Fail("--format 값이 필요합니다.");
                    value = args[index];
                }
                else value = argument["--format=".Length..];
                if (value == "json") format = OutputFormat.Json;
                else if (value == "human") format = OutputFormat.Human;
                else return Fail($"지원하지 않는 출력 형식입니다: {value}");
                continue;
            }

            if (argument == "--config" || argument.StartsWith("--config=", StringComparison.Ordinal))
            {
                string value;
                if (argument == "--config")
                {
                    // 다음 인자가 플래그면 값으로 삼키지 않는다 — --config --format json 이
                    // 조용히 human 출력으로 빠지는 순수성 붕괴를 막는다. 경로가 -로 시작하면 --config= 형식을 쓴다.
                    if (++index >= args.Length || args[index].StartsWith('-')) return Fail("--config 경로가 필요합니다.");
                    value = args[index];
                }
                else value = argument["--config=".Length..];
                if (string.IsNullOrWhiteSpace(value)) return Fail("--config 경로가 필요합니다.");
                configPath = value;
                continue;
            }

            if (argument.Length > 0 && argument[0] == '-')
                return Fail($"알 수 없는 플래그입니다: {argument}");
            files.Add(argument);
        }

        return (new CliOptions(format, strict, configPath, listSuppressions, false, false, files), null);
    }

    private static void WriteHelp(TextWriter output)
    {
        output.WriteLine($"udonlint v{ToolVersion}");
        output.WriteLine("Usage: udonlint [options] [files...]");
        output.WriteLine();
        output.WriteLine("  --format json|human     출력 형식(기본: human)");
        output.WriteLine("  --strict                warning도 실패로 처리");
        output.WriteLine("  --config <path>         설정 파일 경로");
        output.WriteLine("  --list-suppressions     모든 억제와 사유 출력");
        output.WriteLine("  --help                  도움말");
        output.WriteLine("  --version               버전");
    }
}
