namespace UdonLint.Pipeline;

public abstract record LintError(string Message);
public sealed record ConfigError(string Detail) : LintError(Detail);
public sealed record FileError(string Path, string Detail) : LintError($"{Path}: {Detail}");
public sealed record InternalError(string Detail) : LintError(Detail);
