namespace BasePoint.Core.Presentation.AspNetCoreApi.BackgroundServices
{
    public static class BackgroundQueueExtensions
    {
        /// <summary>One instance, both to add items and to process them.</summary>
        public static IServiceCollection AddBackgroundQueue<TQueue>(this IServiceCollection services)
            where TQueue : class, IHostedService
        {
            services.AddSingleton<TQueue>();
            services.AddHostedService(provider => provider.GetRequiredService<TQueue>());

            return services;
        }
    }
}
