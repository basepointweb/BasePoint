using BasePoint.Core.Presentation.AspNetCoreApi.Configurations;
using FluentAssertions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BasePoint.Core.Presentation.AspNetCoreApi.Tests
{
    public class DefaultApiConfigurationTests
    {
        private const string Origin = "https://web.example.com";

        private static async Task<HttpResponseMessage> RequestAsync(string origin, params string[] settings)
        {
            var builder = WebApplication.CreateBuilder(settings);
            builder.WebHost.UseUrls("http://127.0.0.1:0");
            builder.Services.AddAuthentication();
            builder.Services.AddAuthorization();

            await using var app = DefaultApiConfiguration.Configure(builder);
            app.MapGet("/sample", () => Results.Text(new string('a', 4096)));
            await app.StartAsync();

            using var client = new HttpClient();
            var request = new HttpRequestMessage(HttpMethod.Get, app.Urls.First() + "/sample");
            request.Headers.Add("Origin", origin);
            request.Headers.Add("Accept-Encoding", "gzip");

            return await client.SendAsync(request);
        }

        private static string AllowedOrigin(HttpResponseMessage response) =>
            response.Headers.TryGetValues("Access-Control-Allow-Origin", out var values) ? values.Single() : null;

        [Fact]
        public async Task Configure_NoConfiguredOrigin_AllowsAnyOrigin()
        {
            var response = await RequestAsync(Origin);

            AllowedOrigin(response).Should().Be("*");
        }

        [Theory]
        [InlineData("--Cors:AllowedOrigins=https://web.example.com/")]
        [InlineData("--Cors:AllowedOrigins=https://other.example.com; https://web.example.com")]
        [InlineData("--Cors:AllowedOrigins:0=https://web.example.com")]
        public async Task Configure_ConfiguredOrigin_AllowsIt(string setting)
        {
            var response = await RequestAsync(Origin, setting);

            AllowedOrigin(response).Should().Be(Origin);
        }

        [Fact]
        public async Task Configure_OriginNotConfigured_DoesNotAllowIt()
        {
            var response = await RequestAsync("https://intruder.example.com", "--Cors:AllowedOrigins=" + Origin);

            AllowedOrigin(response).Should().BeNull();
        }

        [Fact]
        public async Task Configure_ClientAcceptsGzip_CompressesTheResponse()
        {
            var response = await RequestAsync(Origin);

            response.Content.Headers.ContentEncoding.Should().Contain("gzip");
        }
    }
}
