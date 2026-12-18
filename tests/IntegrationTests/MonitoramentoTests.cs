using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OpenTelemetry.Trace;
using SAED.Web.Services;
using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace SAED.IntegrationTests
{
    // Aplicação com coletor OTLP e webhook de alertas configurados. O webhook é falso: as
    // mensagens ficam em Recebidas.
    public class MonitoramentoFactory : SaedFactory
    {
        public WebhookFalso Webhook { get; } = new();

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Alertas:WebhookUrl"] = "https://alertas.exemplo.invalid/webhook",
                // Ninguém escuta nesta porta: a aplicação precisa funcionar mesmo assim.
                ["OTEL_EXPORTER_OTLP_ENDPOINT"] = "http://127.0.0.1:1",
            }));
            builder.ConfigureTestServices(services =>
                services.AddHttpClient(EnvioDeAlertas.NomeCliente).ConfigurePrimaryHttpMessageHandler(() => Webhook));
        }
    }

    public class WebhookFalso : HttpMessageHandler
    {
        public List<string> Recebidas { get; } = new();

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var corpo = await request.Content!.ReadAsStringAsync(cancellationToken);
            lock (Recebidas)
            {
                Recebidas.Add(corpo);
            }
            return new HttpResponseMessage(HttpStatusCode.OK);
        }

        // Espera até 10 s por uma mensagem que contenha o texto.
        public async Task<string?> EsperarAsync(string texto)
        {
            for (var i = 0; i < 100; i++)
            {
                lock (Recebidas)
                {
                    var corpo = Recebidas.Find(x => x.Contains(texto));
                    if (corpo is not null)
                    {
                        return corpo;
                    }
                }
                await Task.Delay(100);
            }
            return null;
        }
    }

    public class MonitoramentoTests : IClassFixture<MonitoramentoFactory>
    {
        private readonly MonitoramentoFactory _factory;

        public MonitoramentoTests(MonitoramentoFactory factory)
        {
            _factory = factory;
        }

        [Fact]
        public async Task Host_fora_da_lista_e_recusado()
        {
            var client = _factory.CreateSaedClient();
            using var pedido = new HttpRequestMessage(HttpMethod.Get, "/health/live");
            pedido.Headers.Host = "outro-dominio.exemplo";

            var response = await client.Http.SendAsync(pedido);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        [Theory]
        [InlineData("localhost")]
        [InlineData("saed.taciosc.com")]
        public async Task Hosts_permitidos_respondem(string host)
        {
            var client = _factory.CreateSaedClient();
            using var pedido = new HttpRequestMessage(HttpMethod.Get, "/health/live");
            pedido.Headers.Host = host;

            var response = await client.Http.SendAsync(pedido);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        [Fact]
        public async Task OpenTelemetry_liga_com_coletor_configurado_e_a_aplicacao_segue_respondendo()
        {
            var client = await _factory.CreateSaedClient().LoggedInAsync(SaedFactory.AdminEmail, SaedFactory.Senha);

            Assert.NotNull(_factory.Services.GetService<TracerProvider>());
            Assert.Equal(HttpStatusCode.OK, (await client.Http.GetAsync("/administrador/alunos")).StatusCode);
        }

        [Fact]
        public async Task Erro_registrado_vira_alerta_sem_stack_trace()
        {
            _factory.CreateSaedClient();
            var logger = _factory.Services.GetRequiredService<ILoggerFactory>().CreateLogger("SAED.Teste.Alerta");

            logger.LogError(new InvalidOperationException("Falha simulada para o alerta"), "Erro de teste");

            var corpo = await _factory.Webhook.EsperarAsync("SAED.Teste.Alerta");

            Assert.NotNull(corpo);
            Assert.Contains("System.InvalidOperationException: Falha simulada para o alerta", corpo);
            Assert.Contains(@"""text"":", corpo);
            Assert.Contains(@"""content"":", corpo);
            Assert.DoesNotContain("   at ", corpo);
        }

        [Fact]
        public void Alertas_repetidos_e_em_excesso_sao_segurados()
        {
            var envio = new EnvioDeAlertas(new FilaDeAlertas(), null!,
                Options.Create(new AlertasOptions { IntervaloMinutos = 15, MaximoPorHora = 3 }), null!, null!);
            var agora = new DateTimeOffset(2026, 12, 16, 10, 0, 0, TimeSpan.Zero);
            AlertaDeErro Alerta(int minutos, string tipo) => new(agora.AddMinutes(minutos), "Categoria", tipo, "mensagem");

            Assert.True(envio.DeveEnviar(Alerta(0, "A")));
            // Mesmo erro dentro de 15 minutos: segurado.
            Assert.False(envio.DeveEnviar(Alerta(5, "A")));
            Assert.True(envio.DeveEnviar(Alerta(16, "A")));
            Assert.True(envio.DeveEnviar(Alerta(17, "B")));
            // Teto de 3 por hora.
            Assert.False(envio.DeveEnviar(Alerta(18, "C")));
            // Na hora seguinte, volta a enviar.
            Assert.True(envio.DeveEnviar(Alerta(61, "C")));
        }
    }
}
