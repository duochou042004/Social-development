using MessagingApp.Api.Data;
using MessagingApp.Api.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.DependencyInjection;

namespace MessagingApp.Tests.Integration;

// Boots the real API pipeline in-memory (routing, model binding, FluentValidation,
// auth, cookies, exception handling) with external dependencies replaced by
// test doubles: in-memory EF, an in-memory distributed cache, and a fake email
// sender. The "Testing" environment skips DB migration / Mongo index init and
// rate limiting.
public class ApiWebApplicationFactory : WebApplicationFactory<Program>
{
    public readonly FakeEmailSender Email = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");

        builder.ConfigureTestServices(services =>
        {
            // Remove every EF registration tied to MessagingDbContext (options, the
            // EF8 options-configuration, and the context) to avoid provider clashes.
            var efDescriptors = services.Where(d =>
                d.ServiceType == typeof(MessagingDbContext) ||
                d.ServiceType == typeof(DbContextOptions) ||
                (d.ServiceType.IsGenericType &&
                 d.ServiceType.GetGenericArguments().Contains(typeof(MessagingDbContext))))
                .ToList();
            foreach (var d in efDescriptors) services.Remove(d);

            services.AddDbContext<MessagingDbContext>(o => o.UseInMemoryDatabase("integration-tests"));

            // Single in-memory distributed cache (OTP store) shared across the app.
            RemoveAll<IDistributedCache>(services);
            services.AddDistributedMemoryCache();

            // Fake email sender that captures OTPs.
            RemoveAll<IEmailSender>(services);
            services.AddSingleton<IEmailSender>(Email);
        });
    }

    private static void RemoveAll<T>(IServiceCollection services)
    {
        foreach (var d in services.Where(d => d.ServiceType == typeof(T)).ToList())
            services.Remove(d);
    }
}
