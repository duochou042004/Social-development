using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;

namespace MessagingApp.Api.Services;

internal sealed class MediaDurationProbe
{
    private readonly ILogger _logger;

    public MediaDurationProbe(ILogger logger)
    {
        _logger = logger;
    }

    public async Task<int> ReadAsync(
        string filePath,
        CancellationToken cancellationToken)
    {
        try
        {
            using var process = new Process();
            process.StartInfo = new ProcessStartInfo
            {
                FileName = "ffprobe",
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
            };
            process.StartInfo.ArgumentList.Add("-v");
            process.StartInfo.ArgumentList.Add("error");
            process.StartInfo.ArgumentList.Add("-show_entries");
            process.StartInfo.ArgumentList.Add("format=duration");
            process.StartInfo.ArgumentList.Add("-of");
            process.StartInfo.ArgumentList.Add(
                "default=noprint_wrappers=1:nokey=1");
            process.StartInfo.ArgumentList.Add(filePath);

            process.Start();
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(
                cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(15));
            var outputTask = process.StandardOutput.ReadToEndAsync(timeout.Token);
            var errorTask = process.StandardError.ReadToEndAsync(timeout.Token);
            try
            {
                await Task.WhenAll(
                    outputTask,
                    errorTask,
                    process.WaitForExitAsync(timeout.Token));
            }
            catch (OperationCanceledException)
            {
                if (!process.HasExited)
                {
                    process.Kill(entireProcessTree: true);
                }

                if (cancellationToken.IsCancellationRequested)
                {
                    throw;
                }

                _logger.LogWarning(
                    "ffprobe timed out for {FilePath}; media duration will be omitted",
                    filePath);
                return 0;
            }

            var output = await outputTask;
            if (process.ExitCode == 0
                && double.TryParse(
                    output.Trim(),
                    NumberStyles.Float,
                    CultureInfo.InvariantCulture,
                    out var seconds))
            {
                return Math.Max(0, (int)Math.Round(seconds));
            }
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception)
            when (exception is FileNotFoundException
                  or Win32Exception
                  or InvalidOperationException)
        {
            _logger.LogDebug(
                "ffprobe is unavailable; media duration will be omitted for {FilePath}",
                filePath);
        }
        catch (Exception exception)
        {
            _logger.LogWarning(
                exception,
                "Failed to read media duration for {FilePath}",
                filePath);
        }

        return 0;
    }
}
