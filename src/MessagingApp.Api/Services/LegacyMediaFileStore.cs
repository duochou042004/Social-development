namespace MessagingApp.Api.Services;

internal sealed class LegacyMediaFileStore
{
    private static readonly HashSet<string> AllowedDirectories = new(
        ["images", "thumbnails", "videos", "audio", "files"],
        StringComparer.OrdinalIgnoreCase);

    private readonly ILogger _logger;
    private readonly string _mediaRoot;

    public LegacyMediaFileStore(
        IWebHostEnvironment environment,
        ILogger logger)
    {
        _logger = logger;
        _mediaRoot = Path.Combine(environment.WebRootPath, "media");
    }

    public Task<bool> DeleteAsync(string mediaPath, Guid userId)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(mediaPath))
            {
                return Task.FromResult(false);
            }

            var normalized = mediaPath.Replace('\\', '/').Trim('/');
            if (normalized.StartsWith(
                    "media/",
                    StringComparison.OrdinalIgnoreCase))
            {
                normalized = normalized["media/".Length..];
            }

            var segments = normalized.Split(
                '/',
                StringSplitOptions.RemoveEmptyEntries);
            if (segments.Length != 2)
            {
                return Task.FromResult(false);
            }

            var directory = segments[0];
            var fileName = segments[1];
            if (!AllowedDirectories.Contains(directory)
                || Path.GetFileName(fileName) != fileName)
            {
                return Task.FromResult(false);
            }

            var expectedPrefix = directory.Equals(
                "thumbnails",
                StringComparison.OrdinalIgnoreCase)
                ? $"thumb_{userId:D}_"
                : $"{userId:D}_";
            if (!fileName.StartsWith(
                    expectedPrefix,
                    StringComparison.OrdinalIgnoreCase))
            {
                return Task.FromResult(false);
            }

            var directoryPath = Path.GetFullPath(
                Path.Combine(_mediaRoot, directory));
            var fullPath = Path.GetFullPath(
                Path.Combine(directoryPath, fileName));
            var directoryPrefix = directoryPath.TrimEnd(
                    Path.DirectorySeparatorChar)
                + Path.DirectorySeparatorChar;
            var pathComparison = OperatingSystem.IsWindows()
                ? StringComparison.OrdinalIgnoreCase
                : StringComparison.Ordinal;
            if (!fullPath.StartsWith(directoryPrefix, pathComparison))
            {
                return Task.FromResult(false);
            }

            if (!File.Exists(fullPath))
            {
                return Task.FromResult(false);
            }

            File.Delete(fullPath);
            _logger.LogInformation("Legacy media deleted: {Path}", fullPath);
            return Task.FromResult(true);
        }
        catch (Exception exception)
        {
            _logger.LogError(
                exception,
                "Error deleting legacy media path {MediaPath}",
                mediaPath);
            return Task.FromResult(false);
        }
    }

    public string GetPath(string relativePath)
        => Path.Combine(_mediaRoot, relativePath);

}
