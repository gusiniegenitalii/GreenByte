using Greenbyte.Application.Players;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Greenbyte.Infrastructure;

public static class PostgresRegistration
{
    /// <summary>Регистрирует NpgsqlDataSource и MigrationRunner.</summary>
    public static IServiceCollection AddPostgres(this IServiceCollection services, string connectionString)
    {
        services.AddSingleton(NpgsqlDataSource.Create(connectionString));
        services.AddSingleton(sp =>
        {
            var ds = sp.GetRequiredService<NpgsqlDataSource>();
            return new MigrationRunner(() => ds.CreateConnection(),
                sp.GetRequiredService<Microsoft.Extensions.Logging.ILogger<MigrationRunner>>());
        });
        services.AddSingleton<IPlayerStore>(sp =>
            new PostgresPlayerStore(() => sp.GetRequiredService<NpgsqlDataSource>().CreateConnection()));
        return services;
    }
}
