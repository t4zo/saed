using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SAED.Persistence.Data;
using System;
using System.Net;

namespace SAED.Web
{
    public class Program
    {
        public static void Main(string[] args)
        {
            var host = CreateHostBuilder(args).Build();

            using var scope = host.Services.CreateScope();
            try
            {
                var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
#if !DEBUG
                AppContext.SetSwitch("Npgsql.EnableLegacyTimestampBehavior", true);

                context.Database.Migrate();
#endif
            }
            catch (Exception ex)
            {
                var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();
                logger.LogError(ex, "An error occurred while migrating or initializing the database");
            }

            host.Run();
        }

        public static IHostBuilder CreateHostBuilder(string[] args)
        {
            return Host.CreateDefaultBuilder(args)
                .ConfigureWebHostDefaults(webBuilder => { 
                    webBuilder.UseKestrel(options =>
                    {
                        // Não expõe "Server: Kestrel" nas respostas.
                        options.AddServerHeader = false;
#if DEBUG
                        options.Listen(IPAddress.Any, 5001);
#endif
                    });
                    
                    webBuilder.UseStartup<Startup>(); 
                });
        }
    }
}