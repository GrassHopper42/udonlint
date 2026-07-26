using System.Text.Json;
using UdonLint.Pipeline;

namespace UdonLint.Configuration;

public sealed record ConfigLoadResult(LintConfiguration? Configuration, ConfigError? Error);

public static class ConfigLoader
{
    private static readonly HashSet<string> RootKeys = new(StringComparer.Ordinal)
    {
        "include", "exclude", "rules",
    };

    private static readonly HashSet<string> KnownRuleIds = new(StringComparer.Ordinal)
    {
        "C001", "P001", "M001", "M002",
    };

    public static ConfigLoadResult Load(string workingDirectory, string? explicitPath)
    {
        var configPath = explicitPath is null
            ? Path.Combine(workingDirectory, ".udonlint.json")
            : Path.GetFullPath(explicitPath, workingDirectory);

        if (!File.Exists(configPath))
        {
            return explicitPath is null
                ? new ConfigLoadResult(null, null)
                : new ConfigLoadResult(null, new ConfigError($"설정 파일을 찾을 수 없습니다: {Normalize(configPath)}"));
        }

        try
        {
            using var document = JsonDocument.Parse(
                File.ReadAllText(configPath),
                new JsonDocumentOptions { AllowTrailingCommas = false, CommentHandling = JsonCommentHandling.Disallow });

            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                return Invalid("설정 최상위 값은 JSON 객체여야 합니다.");
            }

            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var property in document.RootElement.EnumerateObject())
            {
                if (!RootKeys.Contains(property.Name))
                {
                    return Invalid($"알 수 없는 설정 키입니다: {property.Name}");
                }
                if (!seen.Add(property.Name))
                {
                    return Invalid($"설정 키가 중복되었습니다: {property.Name}");
                }
            }

            if (!TryReadStringArray(document.RootElement, "include", required: true, out var include, out var arrayError))
            {
                return Invalid(arrayError!);
            }
            if (include!.Count == 0)
            {
                return Invalid("include는 하나 이상의 글롭을 포함해야 합니다.");
            }
            if (!TryReadStringArray(document.RootElement, "exclude", required: false, out var exclude, out arrayError))
            {
                return Invalid(arrayError!);
            }

            var rules = new Dictionary<string, bool>(StringComparer.Ordinal);
            if (document.RootElement.TryGetProperty("rules", out var rulesElement))
            {
                if (rulesElement.ValueKind != JsonValueKind.Object)
                {
                    return Invalid("rules는 JSON 객체여야 합니다.");
                }

                var seenRules = new HashSet<string>(StringComparer.Ordinal);
                foreach (var ruleProperty in rulesElement.EnumerateObject())
                {
                    if (!seenRules.Add(ruleProperty.Name))
                    {
                        return Invalid($"규칙 설정이 중복되었습니다: {ruleProperty.Name}");
                    }
                    if (!KnownRuleIds.Contains(ruleProperty.Name))
                    {
                        return Invalid($"알 수 없는 규칙 ID입니다: {ruleProperty.Name}");
                    }
                    if (ruleProperty.Value.ValueKind != JsonValueKind.Object)
                    {
                        return Invalid($"rules.{ruleProperty.Name}는 JSON 객체여야 합니다.");
                    }

                    var ruleSeen = new HashSet<string>(StringComparer.Ordinal);
                    foreach (var option in ruleProperty.Value.EnumerateObject())
                    {
                        if (option.Name != "enabled")
                        {
                            return Invalid($"알 수 없는 설정 키입니다: rules.{ruleProperty.Name}.{option.Name}");
                        }
                        if (!ruleSeen.Add(option.Name))
                        {
                            return Invalid($"설정 키가 중복되었습니다: rules.{ruleProperty.Name}.{option.Name}");
                        }
                        if (option.Value.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                        {
                            return Invalid($"rules.{ruleProperty.Name}.enabled는 true 또는 false여야 합니다.");
                        }
                        rules[ruleProperty.Name] = option.Value.GetBoolean();
                    }
                }
            }

            var root = Path.GetDirectoryName(Path.GetFullPath(configPath))!;
            return new ConfigLoadResult(new LintConfiguration(root, include, exclude ?? [], rules), null);
        }
        catch (JsonException exception)
        {
            return Invalid($"잘못된 JSON 설정입니다: {exception.Message}");
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return Invalid($"설정 파일을 읽을 수 없습니다: {exception.Message}");
        }

        ConfigLoadResult Invalid(string message) => new(null, new ConfigError(message));
    }

    private static bool TryReadStringArray(
        JsonElement root,
        string name,
        bool required,
        out IReadOnlyList<string>? values,
        out string? error)
    {
        values = null;
        error = null;
        if (!root.TryGetProperty(name, out var element))
        {
            if (required) error = $"필수 설정 키가 없습니다: {name}";
            else values = [];
            return !required;
        }
        if (element.ValueKind != JsonValueKind.Array)
        {
            error = $"{name}는 문자열 배열이어야 합니다.";
            return false;
        }
        var result = new List<string>();
        foreach (var item in element.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(item.GetString()))
            {
                error = $"{name}의 모든 항목은 비어 있지 않은 문자열이어야 합니다.";
                return false;
            }
            result.Add(Normalize(item.GetString()!));
        }
        values = result;
        return true;
    }

    private static string Normalize(string path) => path.Replace('\\', '/');
}
