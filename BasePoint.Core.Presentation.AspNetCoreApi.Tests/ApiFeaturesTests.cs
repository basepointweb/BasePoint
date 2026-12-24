using BasePoint.Core.Application.Cqrs.QueryProviders;
using BasePoint.Core.Application.Dtos.Input;
using BasePoint.Core.Application.Dtos.Validators;
using BasePoint.Core.Application.Dtos.Output;
using BasePoint.Core.Application.Services.Interfaces;
using BasePoint.Core.Application.UseCases;
using BasePoint.Core.Presentation.AspNetCoreApi.Configurations;
using BasePoint.Core.Presentation.AspNetCoreApi.Controllers;
using BasePoint.Core.Presentation.AspNetCoreApi.Extensions;
using BasePoint.Core.Presentation.AspNetCoreApi.Security;
using FluentAssertions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ApiExplorer;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using FluentValidation;
using System.Net.Http.Json;
using Swashbuckle.AspNetCore.SwaggerGen;
using System.Net;
using System.Security.Claims;
using System.Text.Encodings.Web;
using Xunit;

namespace BasePoint.Core.Presentation.AspNetCoreApi.Tests
{
    public record SampleListItem(string Name);

    [Route("api/samples")]
    [ApiController]
    public class SampleListController : ListController<SampleListItem>
    {
        public SampleListController(IHttpContextAccessor accessor,
            GetPaginatedResultsUseCase<IListItemOutputCqrsQueryProvider<SampleListItem>, SampleListItem> useCase)
            : base(accessor, useCase)
        {
        }
    }

    [Route("api/restricted-samples")]
    [ApiController]
    public class RestrictedListController : ListController<SampleListItem>
    {
        public RestrictedListController(IHttpContextAccessor accessor,
            GetPaginatedResultsUseCase<IListItemOutputCqrsQueryProvider<SampleListItem>, SampleListItem> useCase)
            : base(accessor, useCase)
        {
        }

        [Authorize(Roles = "Admin")]
        public override Task<ActionResult<PaginatedOutput<SampleListItem>>> GetByFilter(GetPaginatedResultsInput input)
        {
            return base.GetByFilter(input);
        }
    }

    public class ApiFeaturesTests
    {
        private class SampleQueryProvider : IListItemOutputCqrsQueryProvider<SampleListItem>
        {
            public Task<int> Count(IList<SearchFilterInput> filters) => Task.FromResult(1);

            public Task<IList<SampleListItem>> GetPaginatedResults(IList<SearchFilterInput> filters, int pageNumber, int itemsPerPage) =>
                Task.FromResult<IList<SampleListItem>>([new SampleListItem("Sample")]);
        }

        private static void MapSampleList(IServiceCollection services)
        {
            services.AddScoped<IValidator<GetPaginatedResultsInput>, GetPaginatedResultsInputValidator>();
            services.AddScoped<IListItemOutputCqrsQueryProvider<SampleListItem>, SampleQueryProvider>();
            services.AddScoped<GetPaginatedResultsUseCase<IListItemOutputCqrsQueryProvider<SampleListItem>, SampleListItem>>();
        }

        [Theory]
        [InlineData("api/samples", null, 1, HttpStatusCode.Created)]
        [InlineData("api/samples", null, 0, HttpStatusCode.BadRequest)]
        [InlineData("api/restricted-samples", null, 1, HttpStatusCode.Unauthorized)]
        [InlineData("api/restricted-samples", "Guest", 1, HttpStatusCode.Forbidden)]
        [InlineData("api/restricted-samples", "Admin", 1, HttpStatusCode.Created)]
        public async Task ListController_GetByFilter_AnswersThePage(string route, string role, int page, HttpStatusCode expected)
        {
            await using var app = await StartAsync(services: MapSampleList);
            using var client = new HttpClient();

            if (role is not null)
                client.DefaultRequestHeaders.Add("Role", role);

            var response = await client.PostAsJsonAsync($"{app.Urls.First()}/{route}/get-by-filter",
                new GetPaginatedResultsInput { PageNumber = page, ItemsPerPage = 10 });

            response.StatusCode.Should().Be(expected);

            if (expected == HttpStatusCode.Created)
                (await response.Content.ReadAsStringAsync()).Should().Contain("\"name\":\"Sample\"");
        }

        private const string UserId = "0b9c1d5e-2f43-4a57-9d55-3f0a4c2a9e11";

        /// <summary>Authenticates who sends the header "Role".</summary>
        private class HeaderAuthentication(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
            : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
        {
            protected override Task<AuthenticateResult> HandleAuthenticateAsync()
            {
                if (!Request.Headers.TryGetValue("Role", out var role))
                    return Task.FromResult(AuthenticateResult.NoResult());

                var identity = new ClaimsIdentity([new Claim("sub", UserId), new Claim(ClaimTypes.Role, role)], Scheme.Name);

                return Task.FromResult(AuthenticateResult.Success(
                    new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name)));
            }
        }

        private static async Task<WebApplication> StartAsync(
            Action<DefaultApiOptions> configure = null,
            Action<IServiceCollection> services = null)
        {
            var builder = WebApplication.CreateBuilder();
            builder.WebHost.UseUrls("http://127.0.0.1:0");
            builder.Services.AddAuthentication("Header")
                .AddScheme<AuthenticationSchemeOptions, HeaderAuthentication>("Header", null);
            builder.Services.AddAuthorization();
            builder.Services.AddControllers().AddApplicationPart(typeof(SampleListController).Assembly);
            services?.Invoke(builder.Services);

            var app = DefaultApiConfiguration.Configure(builder, configure);
            app.MapGet("/user", (ICurrentUser user) => $"{user.Id}|{user.IsInRole("Admin")}|{user.IsAuthenticated}");
            app.MapGet("/limited", () => "ok").RequireRateLimiting("sample");
            await app.StartAsync();

            return app;
        }

        private static async Task<HttpResponseMessage> GetAsync(WebApplication app, string path, string role = null)
        {
            using var client = new HttpClient();
            var request = new HttpRequestMessage(HttpMethod.Get, app.Urls.First() + path);

            if (role is not null)
                request.Headers.Add("Role", role);

            return await client.SendAsync(request);
        }

        [Fact]
        public async Task CurrentUser_AuthenticatedRequest_ReadsTheClaims()
        {
            await using var app = await StartAsync();

            var response = await GetAsync(app, "/user", "Admin");

            (await response.Content.ReadAsStringAsync()).Should().Be($"{UserId}|True|True");
        }

        [Theory]
        [InlineData(null, HttpStatusCode.Unauthorized)]
        [InlineData("Guest", HttpStatusCode.Forbidden)]
        [InlineData("Admin", HttpStatusCode.OK)]
        public async Task Configure_AuthenticationRequired_ProtectsEndpointsWithoutAttribute(string role, HttpStatusCode expected)
        {
            await using var app = await StartAsync(options => options.RequireAuthentication("Admin"));

            var response = await GetAsync(app, "/user", role);

            response.StatusCode.Should().Be(expected);
        }

        [Fact]
        public async Task AddIpRateLimit_AboveTheLimit_AnswersTheErrorMessage()
        {
            await using var app = await StartAsync(
                options => options.UseMiddlewares = web => web.UseRateLimiter(),
                services => services.AddIpRateLimit("sample", 1, TimeSpan.FromMinutes(10)));

            var first = await GetAsync(app, "/limited");
            var second = await GetAsync(app, "/limited");

            first.StatusCode.Should().Be(HttpStatusCode.OK);
            second.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
            (await second.Content.ReadAsStringAsync())
                .Should().Be("[{\"code\":\"011\",\"message\":\"Too many requests. Try again later.\"}]");
        }

        [Fact]
        public async Task ListController_DescribesTheRouteAndTheOutputType()
        {
            await using var app = await StartAsync();

            var action = app.Services.GetRequiredService<IApiDescriptionGroupCollectionProvider>()
                .ApiDescriptionGroups.Items.SelectMany(group => group.Items)
                .Single(item => item.RelativePath == "api/samples/get-by-filter");

            action.HttpMethod.Should().Be("POST");
            action.SupportedResponseTypes.Should().ContainSingle(x => x.StatusCode == 201)
                .Which.Type.Should().Be(typeof(PaginatedOutput<SampleListItem>));
        }

        [Theory]
        [InlineData(false, 0)]
        [InlineData(true, 1)]
        public async Task Configure_SwaggerBearer_AddsTheSecurityDefinition(bool enabled, int definitions)
        {
            await using var app = await StartAsync(options => options.SwaggerBearerAuthentication = enabled);

            var swagger = app.Services.GetRequiredService<IOptions<SwaggerGenOptions>>().Value;

            swagger.SwaggerGeneratorOptions.SecuritySchemes.Should().HaveCount(definitions);
        }

        [Fact]
        public async Task ToByteArray_ReturnsTheContentOrNull()
        {
            var file = new FormFile(new MemoryStream([1, 2, 3]), 0, 3, "file", "sample.bin");

            (await file.ToByteArrayAsync()).Should().Equal(1, 2, 3);
            (await ((IFormFile)null).ToByteArrayAsync()).Should().BeNull();
        }
    }
}
