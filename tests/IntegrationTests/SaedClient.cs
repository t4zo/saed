using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace SAED.IntegrationTests
{
    public class SaedClient
    {
        private static readonly Regex TokenRegex = new(
            "name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"",
            RegexOptions.Compiled);

        public HttpClient Http { get; }

        public SaedClient(HttpClient http)
        {
            Http = http;
        }

        public static string GetAntiforgeryToken(string html) =>
            TryGetAntiforgeryToken(html) ?? throw new InvalidOperationException("A página não tem token antiforgery.");

        public static string? TryGetAntiforgeryToken(string html)
        {
            var match = TokenRegex.Match(html);
            return match.Success ? WebUtility.HtmlDecode(match.Groups[1].Value) : null;
        }

        // A tela de login fica em "/".
        public async Task<HttpResponseMessage> LoginAsync(string usuario, string senha)
        {
            var page = await Http.GetStringAsync("/");
            var form = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["Input.Email"] = usuario,
                ["Input.Password"] = senha,
                ["__RequestVerificationToken"] = GetAntiforgeryToken(page),
            });
            return await Http.PostAsync("/", form);
        }

        // O aluno entra em /aluno com o CPF e o código de acesso.
        public async Task<HttpResponseMessage> LoginDoAlunoAsync(string cpf, string codigo)
        {
            var page = await Http.GetStringAsync("/aluno");
            var form = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["Input.Cpf"] = cpf,
                ["Input.Codigo"] = codigo,
                ["__RequestVerificationToken"] = GetAntiforgeryToken(page),
            });
            return await Http.PostAsync("/aluno", form);
        }

        public async Task<SaedClient> AlunoLoggedInAsync(string cpf, string codigo)
        {
            var response = await LoginDoAlunoAsync(cpf, codigo);
            if (response.StatusCode != HttpStatusCode.Redirect)
            {
                throw new HttpRequestException($"Login do aluno falhou: HTTP {(int)response.StatusCode}");
            }
            return this;
        }

        public async Task<SaedClient> LoggedInAsync(string usuario, string senha)
        {
            var response = await LoginAsync(usuario, senha);
            if (response.StatusCode != HttpStatusCode.Redirect)
            {
                throw new HttpRequestException($"Login de {usuario} falhou: HTTP {(int)response.StatusCode}");
            }
            return this;
        }
    }
}
