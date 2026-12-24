using BasePoint.Core.Application.Services;
using BasePoint.Core.Application.Services.Interfaces;
using BasePoint.Core.Logging;
using BasePoint.Core.Presentation.AspNetCoreApi.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.SwaggerGen;
using System.IO.Compression;
using System.Text.Json.Serialization;

namespace BasePoint.Core.Presentation.AspNetCoreApi.Configurations
{
    public static class DefaultApiConfiguration
    {
        private static void MapDefaultApplicationServices(IServiceCollection service)
        {
            service.AddScoped<ITokenAuthentication, TokenAuthentication>();
            service.AddHttpContextAccessor();
            service.TryAddScoped<ICurrentUser, CurrentUser>();
        }

        /// <summary>
        /// Origins of "Cors:AllowedOrigins": a list, or one text separated by ';' or ','.
        /// </summary>
        private static string[] GetAllowedOrigins(IConfiguration configuration)
        {
            var section = configuration.GetSection("Cors:AllowedOrigins");

            var values = section.Value is null
                ? section.GetChildren().Select(child => child.Value)
                : section.Value.Split([';', ',']);

            return values
                .Where(origin => !string.IsNullOrWhiteSpace(origin))
                .Select(origin => origin.Trim().TrimEnd('/'))
                .ToArray();
        }

        private static void MapAuthenticationRequirement(IServiceCollection service, string[] roles)
        {
            var policy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser();

            if (roles.Length > 0)
                policy.RequireRole(roles);

            service.AddAuthorization(options => options.FallbackPolicy = policy.Build());
        }

        private static void MapSwaggerBearerAuthentication(SwaggerGenOptions options)
        {
            var scheme = new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT",
                Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" }
            };

            options.AddSecurityDefinition("Bearer", scheme);
            options.AddSecurityRequirement(new OpenApiSecurityRequirement { [scheme] = Array.Empty<string>() });
        }

        public static WebApplication Configure(WebApplicationBuilder builder)
        {
            return Configure(builder, null);
        }

        public static WebApplication Configure(WebApplicationBuilder builder, Action<DefaultApiOptions> configure)
        {
            var apiOptions = new DefaultApiOptions();

            configure?.Invoke(apiOptions);

            // Add services to the container.

            builder.Services.AddControllers().AddJsonOptions(opt =>
            {
                opt.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
            });
            // Learn more about configuring Swagger/OpenAPI at https://aka.ms/aspnetcore/swashbuckle
            builder.Services.AddEndpointsApiExplorer();
            builder.Services.AddSwaggerGen();
            builder.Services.Configure<GzipCompressionProviderOptions>(options => options.Level = CompressionLevel.Optimal);
            builder.Services.AddResponseCompression(options => { options.Providers.Add<GzipCompressionProvider>(); });
            MapDefaultApplicationServices(builder.Services);

            if (apiOptions.AuthenticationIsRequired)
                MapAuthenticationRequirement(builder.Services, apiOptions.RequiredRoles);

            if (apiOptions.SwaggerBearerAuthentication)
                builder.Services.Configure<SwaggerGenOptions>(MapSwaggerBearerAuthentication);

            var section = builder.Configuration.GetSection("AppSettings");

            var app = builder.Build();

            BasePointLog.LoggerFactory = app.Services.GetRequiredService<ILoggerFactory>();

            // Configure the HTTP request pipeline.
            if (app.Environment.IsDevelopment())
            {
                app.UseSwagger();
                app.UseSwaggerUI();
            }

            app.UseResponseCompression();
            app.UseHttpsRedirection();
            app.UseStaticFiles();
            app.UseRouting();

            var allowedOrigins = GetAllowedOrigins(app.Configuration);

            app.UseCors(c =>
            {
                c.AllowAnyHeader();
                c.AllowAnyMethod();

                if (allowedOrigins.Length == 0)
                    c.AllowAnyOrigin();
                else
                    c.WithOrigins(allowedOrigins);
            });

            app.UseAuthentication();
            app.UseAuthorization();

            apiOptions.UseMiddlewares?.Invoke(app);

            app.MapControllers();

            return app;
        }
    }
}