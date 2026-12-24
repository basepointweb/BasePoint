using BasePoint.Core.Application.Services;
using BasePoint.Core.Application.Services.Interfaces;
using BasePoint.Core.Logging;
using Microsoft.AspNetCore.ResponseCompression;
using System.IO.Compression;
using System.Text.Json.Serialization;

namespace BasePoint.Core.Presentation.AspNetCoreApi.Configurations
{
    public static class DefaultApiConfiguration
    {
        private static void MapDefaultApplicationServices(IServiceCollection service)
        {
            service.AddScoped<ITokenAuthentication, TokenAuthentication>();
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

        public static WebApplication Configure(WebApplicationBuilder builder)
        {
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

            app.MapControllers();

            return app;
        }
    }
}