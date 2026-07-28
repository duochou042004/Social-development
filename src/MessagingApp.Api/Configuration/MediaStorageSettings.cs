using System.Text.RegularExpressions;

namespace MessagingApp.Api.Configuration;

public sealed class MediaStorageSettings
{
    public const string SectionName = "MediaStorage";
    public const string FileSystemProvider = "FileSystem";
    public const string S3Provider = "S3";

    public string Provider { get; set; } = FileSystemProvider;
    public string FileSystemRoot { get; set; } = "App_Data/media";
    public string ServiceUrl { get; set; } = string.Empty;
    public string Region { get; set; } = "us-east-1";
    public string BucketName { get; set; } = "messaging-media";
    public string AccessKey { get; set; } = string.Empty;
    public string SecretKey { get; set; } = string.Empty;
    public bool ForcePathStyle { get; set; }
    public bool AutoCreateBucket { get; set; }
}

public static partial class MediaStorageSettingsValidator
{
    public static IReadOnlyList<string> GetErrors(
        MediaStorageSettings settings,
        bool isProduction)
    {
        var errors = new List<string>();
        var provider = settings.Provider?.Trim();

        if (!string.Equals(
                provider,
                MediaStorageSettings.FileSystemProvider,
                StringComparison.OrdinalIgnoreCase)
            && !string.Equals(
                provider,
                MediaStorageSettings.S3Provider,
                StringComparison.OrdinalIgnoreCase))
        {
            errors.Add("MediaStorage:Provider must be either FileSystem or S3.");
            return errors;
        }

        if (string.Equals(
                provider,
                MediaStorageSettings.FileSystemProvider,
                StringComparison.OrdinalIgnoreCase))
        {
            if (string.IsNullOrWhiteSpace(settings.FileSystemRoot))
            {
                errors.Add("MediaStorage:FileSystemRoot is required for FileSystem storage.");
            }

            if (isProduction)
            {
                errors.Add(
                    "MediaStorage:Provider must be S3 in Production so uploads survive API container replacement and horizontal scaling.");
            }

            return errors;
        }

        if (string.IsNullOrWhiteSpace(settings.Region))
        {
            errors.Add("MediaStorage:Region is required for S3 storage.");
        }

        var bucketName = settings.BucketName?.Trim();
        if (string.IsNullOrWhiteSpace(bucketName)
            || !BucketNamePattern().IsMatch(bucketName))
        {
            errors.Add(
                "MediaStorage:BucketName must be a valid lowercase S3 bucket name (3-63 characters).");
        }

        var hasAccessKey = !string.IsNullOrWhiteSpace(settings.AccessKey);
        var hasSecretKey = !string.IsNullOrWhiteSpace(settings.SecretKey);
        if (hasAccessKey != hasSecretKey)
        {
            errors.Add(
                "MediaStorage:AccessKey and MediaStorage:SecretKey must either both be supplied or both be omitted for the default AWS credential chain.");
        }
        else if (isProduction
                 && hasAccessKey
                 && (LooksLikePlaceholder(settings.AccessKey)
                     || LooksLikePlaceholder(settings.SecretKey)))
        {
            errors.Add(
                "MediaStorage:AccessKey and MediaStorage:SecretKey must not contain placeholder values in Production.");
        }

        if (!string.IsNullOrWhiteSpace(settings.ServiceUrl))
        {
            if (!Uri.TryCreate(settings.ServiceUrl.Trim(), UriKind.Absolute, out var serviceUrl)
                || (serviceUrl.Scheme != Uri.UriSchemeHttp
                    && serviceUrl.Scheme != Uri.UriSchemeHttps)
                || !string.IsNullOrEmpty(serviceUrl.UserInfo)
                || !string.IsNullOrEmpty(serviceUrl.Query)
                || !string.IsNullOrEmpty(serviceUrl.Fragment)
                || serviceUrl.AbsolutePath != "/")
            {
                errors.Add(
                    "MediaStorage:ServiceUrl must be an exact HTTP or HTTPS origin without a path, query, or credentials.");
            }
            else if (isProduction
                     && !serviceUrl.Scheme.Equals(
                         Uri.UriSchemeHttps,
                         StringComparison.OrdinalIgnoreCase))
            {
                errors.Add("MediaStorage:ServiceUrl must use HTTPS in Production.");
            }
            else if (isProduction && serviceUrl.IsLoopback)
            {
                errors.Add(
                    "MediaStorage:ServiceUrl cannot use a loopback host in Production.");
            }
        }

        if (isProduction && settings.AutoCreateBucket)
        {
            errors.Add(
                "MediaStorage:AutoCreateBucket must be false in Production; provision the bucket with deployment infrastructure.");
        }

        return errors;
    }

    private static bool LooksLikePlaceholder(string? value)
    {
        var normalized = value?.Trim() ?? string.Empty;
        return normalized.StartsWith("YOUR_", StringComparison.OrdinalIgnoreCase)
               || normalized.StartsWith(
                   "REPLACE_",
                   StringComparison.OrdinalIgnoreCase)
               || normalized.Contains(
                   "CHANGEME",
                   StringComparison.OrdinalIgnoreCase)
               || normalized.Contains(
                   "CHANGETHIS",
                   StringComparison.OrdinalIgnoreCase);
    }

    [GeneratedRegex(
        "^(?!\\d+\\.\\d+\\.\\d+\\.\\d+$)(?!.*\\.\\.)(?!.*\\.-)(?!.*-\\.)(?=.{3,63}$)[a-z0-9][a-z0-9.-]*[a-z0-9]$",
        RegexOptions.CultureInvariant)]
    private static partial Regex BucketNamePattern();
}
