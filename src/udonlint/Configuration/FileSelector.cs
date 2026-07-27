using Microsoft.Extensions.FileSystemGlobbing;
using UdonLint.Pipeline;

namespace UdonLint.Configuration;

public sealed record FileSelection(IReadOnlyList<string> Files, IReadOnlyList<LintError> Errors, string ProjectRoot);

public static class FileSelector
{
    public static FileSelection Select(
        string workingDirectory,
        LintConfiguration? configuration,
        IReadOnlyList<string> directFiles)
    {
        var projectRoot = configuration?.ProjectRoot ?? Path.GetFullPath(workingDirectory);
        if (directFiles.Count > 0)
        {
            var errors = new List<LintError>();
            var resolved = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var suppliedPath in directFiles)
            {
                var fullPath = Path.GetFullPath(suppliedPath, workingDirectory);
                var relative = PathUtil.Normalize(Path.GetRelativePath(projectRoot, fullPath));
                // 존재 확인이 exclude 판정보다 먼저다 — 없는 파일이 exclude에 걸리면
                // FileError(exit 3)가 ConfigError(exit 2)로 강등되어 우선순위 계약이 깨진다.
                if (!File.Exists(fullPath))
                {
                    errors.Add(new FileError(PathUtil.Normalize(suppliedPath), "파일을 찾을 수 없습니다."));
                    continue;
                }
                if (configuration is not null && MatchesAny(configuration.Exclude, relative))
                {
                    errors.Add(new ConfigError($"범위 밖 파일입니다(exclude와 일치): {relative}"));
                    continue;
                }
                if (!string.Equals(Path.GetExtension(fullPath), ".cs", StringComparison.OrdinalIgnoreCase))
                {
                    errors.Add(new ConfigError($"C# 파일만 직접 지정할 수 있습니다: {PathUtil.Normalize(suppliedPath)}"));
                    continue;
                }
                resolved.Add(fullPath);
            }
            return new FileSelection(resolved.Order(StringComparer.Ordinal).ToArray(), errors, projectRoot);
        }

        if (configuration is null)
        {
            return new FileSelection([], [new ConfigError("파일 인자가 없고 .udonlint.json 설정도 없습니다.")], projectRoot);
        }

        var matcher = CreateMatcher(configuration.Include, configuration.Exclude);
        var files = matcher.GetResultsInFullPath(projectRoot)
            .Where(path => string.Equals(Path.GetExtension(path), ".cs", StringComparison.OrdinalIgnoreCase))
            .Order(StringComparer.Ordinal)
            .ToArray();
        if (files.Length == 0)
        {
            return new FileSelection([], [new ConfigError("include 글롭과 일치하는 C# 파일이 없습니다.")], projectRoot);
        }
        return new FileSelection(files, [], projectRoot);
    }

    private static bool MatchesAny(IEnumerable<string> patterns, string path)
    {
        foreach (var pattern in patterns)
        {
            var matcher = new Matcher(StringComparison.OrdinalIgnoreCase);
            matcher.AddInclude(PathUtil.Normalize(pattern));
            if (matcher.Match(path).HasMatches) return true;
        }
        return false;
    }

    private static Matcher CreateMatcher(IEnumerable<string> include, IEnumerable<string> exclude)
    {
        var matcher = new Matcher(StringComparison.OrdinalIgnoreCase);
        foreach (var pattern in include) matcher.AddInclude(PathUtil.Normalize(pattern));
        foreach (var pattern in exclude) matcher.AddExclude(PathUtil.Normalize(pattern));
        return matcher;
    }
}
