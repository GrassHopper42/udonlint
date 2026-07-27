namespace UdonLint;

internal static class PathUtil
{
    public static string Normalize(string path) => path.Replace('\\', '/');
}
