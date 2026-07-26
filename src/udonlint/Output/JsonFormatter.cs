using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using UdonLint.Pipeline;

namespace UdonLint.Output;

public static class JsonFormatter
{
    public static string Format(LintResult result)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions
        {
            Indented = true,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        }))
        {
            writer.WriteStartObject();
            writer.WriteNumber("schema_version", 1);
            writer.WritePropertyName("diagnostics");
            writer.WriteStartArray();
            foreach (var diagnostic in result.Diagnostics)
            {
                writer.WriteStartObject();
                writer.WriteString("rule_id", diagnostic.RuleId);
                writer.WriteString("sub_pattern", diagnostic.SubPattern);
                writer.WriteString("severity", Lower(diagnostic.Severity));
                writer.WritePropertyName("location");
                writer.WriteStartObject();
                writer.WriteString("path", diagnostic.Location.Path);
                writer.WriteNumber("line", diagnostic.Location.Line);
                writer.WriteNumber("column", diagnostic.Location.Column);
                writer.WriteEndObject();
                writer.WriteString("explanation", diagnostic.Explanation);
                writer.WriteString("suggested_fix", diagnostic.SuggestedFix);
                writer.WriteString("fix_confidence", Lower(diagnostic.FixConfidence));
                writer.WriteEndObject();
            }
            writer.WriteEndArray();
            writer.WritePropertyName("errors");
            writer.WriteStartArray();
            foreach (var error in result.Errors)
            {
                writer.WriteStartObject();
                writer.WriteString("kind", error switch
                {
                    ConfigError => "config",
                    FileError => "file",
                    InternalError => "internal",
                    _ => "internal",
                });
                writer.WriteString("message", error.Message);
                writer.WriteEndObject();
            }
            writer.WriteEndArray();
            writer.WriteEndObject();
        }
        return Encoding.UTF8.GetString(stream.ToArray()) + Environment.NewLine;
    }

    public static string FormatSuppressions(LintResult result)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions
        {
            Indented = true,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        }))
        {
            writer.WriteStartObject();
            writer.WriteNumber("schema_version", 1);
            writer.WritePropertyName("suppressions");
            writer.WriteStartArray();
            foreach (var suppression in result.Suppressions)
            {
                writer.WriteStartObject();
                writer.WriteString("path", suppression.Path);
                writer.WriteNumber("line", suppression.Line);
                writer.WritePropertyName("rule_ids");
                writer.WriteStartArray();
                foreach (var ruleId in suppression.RuleIds) writer.WriteStringValue(ruleId);
                writer.WriteEndArray();
                if (suppression.Reason is null) writer.WriteNull("reason");
                else writer.WriteString("reason", suppression.Reason);
                writer.WriteBoolean("valid", suppression.IsValid);
                writer.WriteEndObject();
            }
            writer.WriteEndArray();
            writer.WritePropertyName("errors");
            writer.WriteStartArray();
            foreach (var error in result.Errors) writer.WriteStringValue(error.Message);
            writer.WriteEndArray();
            writer.WriteEndObject();
        }
        return Encoding.UTF8.GetString(stream.ToArray()) + Environment.NewLine;
    }

    private static string Lower<T>(T value) where T : struct, Enum =>
        value.ToString().ToLowerInvariant();
}
