using UdonLint.Output;
using UdonLint.Pipeline;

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
    public static int Run(
        string[] args,
        TextWriter standardOutput,
        TextWriter standardError,
        string? workingDirectory = null)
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
            standardOutput.WriteLine("0.0.1");
            return 0;
        }

        var options = parse.Options ?? new CliOptions(OutputFormat.Human, false, null, false, false, false, []);
        var result = parse.Error is null
            ? new LintRunner().Run(new LintRequest(workingDirectory, options.ConfigPath, options.Files))
            : new LintResult([], [new ConfigError(parse.Error)], [], Path.GetFullPath(workingDirectory));

        var output = options.ListSuppressions
            ? options.Format == OutputFormat.Json ? JsonFormatter.FormatSuppressions(result) : HumanFormatter.FormatSuppressions(result)
            : options.Format == OutputFormat.Json ? JsonFormatter.Format(result) : HumanFormatter.Format(result, ReferenceEquals(standardOutput, Console.Out) && !Console.IsOutputRedirected);
        standardOutput.Write(output);
        return ToExitCode(result, options.Strict ? DiagnosticSeverity.Warning : DiagnosticSeverity.Error);
    }

    public static int ToExitCode(LintResult result, DiagnosticSeverity threshold)
    {
        ArgumentNullException.ThrowIfNull(result);
        if (result.Errors.Any(error => error is InternalError or FileError)) return 3;
        if (result.Errors.Any(error => error is ConfigError)) return 2;
        return result.Diagnostics.Any(diagnostic => diagnostic.Severity >= threshold) ? 1 : 0;
    }

    public static (CliOptions? Options, string? Error) ParseArguments(string[] args)
    {
        var format = OutputFormat.Human;
        var strict = false;
        string? configPath = null;
        var listSuppressions = false;
        var files = new List<string>();
        var positionalOnly = false;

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
                    if (++index >= args.Length) return (new CliOptions(format, strict, configPath, listSuppressions, false, false, files), "--format 값이 필요합니다.");
                    value = args[index];
                }
                else value = argument["--format=".Length..];
                if (value == "json") format = OutputFormat.Json;
                else if (value == "human") format = OutputFormat.Human;
                else return (new CliOptions(format, strict, configPath, listSuppressions, false, false, files), $"지원하지 않는 출력 형식입니다: {value}");
                continue;
            }

            if (argument == "--config" || argument.StartsWith("--config=", StringComparison.Ordinal))
            {
                string value;
                if (argument == "--config")
                {
                    if (++index >= args.Length) return (new CliOptions(format, strict, configPath, listSuppressions, false, false, files), "--config 경로가 필요합니다.");
                    value = args[index];
                }
                else value = argument["--config=".Length..];
                if (string.IsNullOrWhiteSpace(value)) return (new CliOptions(format, strict, configPath, listSuppressions, false, false, files), "--config 경로가 필요합니다.");
                configPath = value;
                continue;
            }

            if (argument.Length > 0 && argument[0] == '-')
                return (new CliOptions(format, strict, configPath, listSuppressions, false, false, files), $"알 수 없는 플래그입니다: {argument}");
            files.Add(argument);
        }

        return (new CliOptions(format, strict, configPath, listSuppressions, false, false, files), null);
    }

    private static void WriteHelp(TextWriter output)
    {
        output.WriteLine("udonlint v0.0.1");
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
