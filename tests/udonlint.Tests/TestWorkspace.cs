using System.Text;

namespace UdonLint.Tests;

internal sealed class TestWorkspace : IDisposable
{
    public TestWorkspace()
    {
        Root = Path.Combine(Path.GetTempPath(), "udonlint-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Root);
    }

    public string Root { get; }

    public string Write(string relativePath, string contents, Encoding? encoding = null)
    {
        var path = Path.Combine(Root, relativePath.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, contents, encoding ?? new UTF8Encoding(false));
        return path;
    }

    public void Dispose()
    {
        // AV 스캔 등으로 일시 잠긴 파일 때문에 무관한 테스트가 깨지는 것보다
        // 임시 디렉토리 하나를 흘리는 쪽이 낫다.
        try
        {
            if (Directory.Exists(Root)) Directory.Delete(Root, recursive: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            try
            {
                Thread.Sleep(50);
                if (Directory.Exists(Root)) Directory.Delete(Root, recursive: true);
            }
            catch (Exception retry) when (retry is IOException or UnauthorizedAccessException)
            {
            }
        }
    }
}
