namespace RelayFox.Api.Shared.Retention;

public static class RetentionExtensions
{
    public static IServiceCollection AddRetention(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<RetentionOptions>()
            .BindConfiguration(RetentionOptions.SectionName)
            .ValidateDataAnnotations()
            .Validate(options => options.Interval >= TimeSpan.FromMinutes(1), "Retention:Interval must be at least 1 minute.")
            .ValidateOnStart();
        services.AddSingleton<RetentionRunner>();

        if (configuration.GetValue(RetentionOptions.SectionName + ":" + nameof(RetentionOptions.Enabled), defaultValue: true))
        {
            services.AddHostedService<RetentionService>();
        }

        return services;
    }

    public static DateTimeOffset Cutoff(this DateTimeOffset now, int days) => now - TimeSpan.FromDays(days);
}
