namespace WslManager.Core;

internal static class TempFile
{
    /// <summary>백신 등이 잠시 잡고 있어도 본 작업의 결과를 가리지 않도록 예외를 던지지 않는다.</summary>
    public static async Task TryDeleteAsync(string path)
    {
        for (var attempt = 0; attempt < 5; attempt++)
        {
            try { File.Delete(path); return; }
            catch (DirectoryNotFoundException) { return; }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { await Task.Delay(200).ConfigureAwait(false); }
        }
    }
}
