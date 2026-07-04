using MessagingApp.Api.DTOs;
using MessagingApp.Api.Validators;
using Xunit;

namespace MessagingApp.Tests;

public class AuthValidatorTests
{
    private static readonly RegisterRequestValidator Register = new();
    private static readonly LoginRequestValidator Login = new();
    private static readonly SendOtpRequestValidator SendOtp = new();

    [Fact]
    public void Register_Valid_Passes()
    {
        var result = Register.Validate(new RegisterRequest
        {
            Email = "user@example.com",
            Otp = "123456",
            DisplayName = "Valid Name"
        });

        Assert.True(result.IsValid);
    }

    [Theory]
    [InlineData("", "123456", "Name")]           // missing email
    [InlineData("not-an-email", "123456", "Name")] // bad email
    [InlineData("user@example.com", "123", "Name")] // OTP wrong length
    [InlineData("user@example.com", "123456", "A")] // display name too short
    [InlineData("user@example.com", "", "Name")]    // missing OTP
    public void Register_Invalid_Fails(string email, string otp, string displayName)
    {
        var result = Register.Validate(new RegisterRequest
        {
            Email = email,
            Otp = otp,
            DisplayName = displayName
        });

        Assert.False(result.IsValid);
    }

    [Theory]
    [InlineData("user@example.com", "123456", true)]
    [InlineData("bad-email", "123456", false)]
    [InlineData("user@example.com", "12", false)]
    public void Login_Validation(string email, string otp, bool expected)
    {
        var result = Login.Validate(new LoginRequest { Email = email, Otp = otp });
        Assert.Equal(expected, result.IsValid);
    }

    [Theory]
    [InlineData("user@example.com", true)]
    [InlineData("", false)]
    [InlineData("nope", false)]
    public void SendOtp_Validation(string email, bool expected)
    {
        var result = SendOtp.Validate(new SendOtpRequest { Email = email });
        Assert.Equal(expected, result.IsValid);
    }
}
