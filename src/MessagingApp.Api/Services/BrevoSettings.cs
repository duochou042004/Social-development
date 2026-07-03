namespace MessagingApp.Api.Services;

public class BrevoSettings
{
    // Supplied by the project owner via configuration/environment
    // (BrevoSettings__ApiKey). Never commit a real key.
    public string ApiKey { get; set; } = string.Empty;
    public string SenderEmail { get; set; } = "no-reply@example.com";
    public string SenderName { get; set; } = "ChatApp";
}
