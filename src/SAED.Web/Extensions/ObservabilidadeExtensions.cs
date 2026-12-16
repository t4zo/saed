using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using OpenTelemetry;
using OpenTelemetry.Logs;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using System.Reflection;

namespace SAED.Web.Extensions
{
    public static class ObservabilidadeExtensions
    {
        // Rastreamento, métricas e logs via OpenTelemetry (OTLP). Só liga quando há um coletor
        // configurado pelas variáveis padrão do OpenTelemetry, por exemplo:
        //   OTEL_EXPORTER_OTLP_ENDPOINT=http://otel-collector:4317
        //   OTEL_EXPORTER_OTLP_HEADERS=Authorization=...      (se o coletor pedir)
        //   OTEL_SERVICE_NAME=saed                            (padrão: saed)
        // Sem coletor, nada muda: os logs continuam em JSON no console.
        public static IServiceCollection AddObservabilidade(this IServiceCollection services, IConfiguration configuration)
        {
            if (string.IsNullOrWhiteSpace(configuration["OTEL_EXPORTER_OTLP_ENDPOINT"]))
            {
                return services;
            }

            var versao = typeof(ObservabilidadeExtensions).Assembly
                .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;

            services.AddOpenTelemetry()
                .ConfigureResource(recurso => recurso.AddService(
                    serviceName: configuration["OTEL_SERVICE_NAME"] ?? "saed",
                    serviceVersion: versao))
                .WithTracing(rastreamento => rastreamento
                    .AddAspNetCoreInstrumentation(opcoes =>
                    {
                        // Health checks e arquivos estáticos só fariam ruído.
                        opcoes.Filter = contexto => !EhRuido(contexto.Request.Path);
                    })
                    .AddHttpClientInstrumentation()
                    .AddNpgsql())
                .WithMetrics(metricas => metricas
                    .AddAspNetCoreInstrumentation()
                    .AddHttpClientInstrumentation()
                    .AddMeter("System.Runtime")
                    .AddMeter("Npgsql"))
                .WithLogging()
                .UseOtlpExporter();

            return services;
        }

        private static bool EhRuido(PathString caminho) =>
            caminho.StartsWithSegments("/health")
            || caminho.StartsWithSegments("/dist")
            || caminho.StartsWithSegments("/lib")
            || caminho.StartsWithSegments("/favicon.ico");
    }
}
