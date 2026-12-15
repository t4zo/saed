using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SAED.Persistence.Data;
using SAED.Web.Extensions;
using System;
using System.Net;
using System.Threading.Tasks;

namespace SAED.Web
{
    public class Program
    {
        public static async Task Main(string[] args)
        {
            var host = CreateHostBuilder(args).Build();

            await PrepareDatabaseAsync(host);

            await host.RunAsync();
        }

        // Aplica as migrations e o seed ANTES de aceitar requisições. Se algo falhar, o processo
        // termina com erro em vez de subir com o banco num estado incompatível com o código.
        // Para rodar as migrations como etapa separada do deploy, defina Database__MigrateOnStartup=false.
        private static async Task PrepareDatabaseAsync(IHost host)
        {
            using var scope = host.Services.CreateScope();
            var services = scope.ServiceProvider;
            var logger = services.GetRequiredService<ILogger<Program>>();
            var configuration = services.GetRequiredService<IConfiguration>();
            var environment = services.GetRequiredService<IHostEnvironment>();

            try
            {
                if (configuration.GetValue("Database:MigrateOnStartup", true))
                {
                    var context = services.GetRequiredService<ApplicationDbContext>();
                    await context.Database.MigrateAsync();
                }

                // Dados de demonstração (avaliações 2021, salas, turmas e alunos fictícios) só em Development.
                await services.SeedDatabaseAsync(includeDemoData: environment.IsDevelopment());
            }
            catch (Exception ex)
            {
                logger.LogCritical(ex, "Falha ao migrar ou popular o banco de dados. A aplicação não será iniciada.");
                throw;
            }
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