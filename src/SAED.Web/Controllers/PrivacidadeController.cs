using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using SAED.Web.Options;

namespace SAED.Web.Controllers
{
    // Aviso de privacidade (LGPD): que dados o sistema guarda, para quê e por quanto tempo.
    // O contato do responsável vem da configuração "Privacidade:Contato", se houver.
    [AllowAnonymous]
    [Route("privacidade")]
    public class PrivacidadeController : Controller
    {
        private readonly IConfiguration _configuration;
        private readonly RetencaoOptions _retencao;

        public PrivacidadeController(IConfiguration configuration, IOptions<RetencaoOptions> retencao)
        {
            _configuration = configuration;
            _retencao = retencao.Value;
        }

        [HttpGet("")]
        public IActionResult Index()
        {
            ViewData["Contato"] = _configuration["Privacidade:Contato"];
            return View(_retencao);
        }
    }
}
