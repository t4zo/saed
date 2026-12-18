using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using System.Diagnostics;

namespace SAED.Web.Controllers
{
    // Destino do UseExceptionHandler("/Error") e do UseStatusCodePagesWithReExecute("/Error/{0}").
    // Sem verbo fixo: a re-execução preserva o método da requisição original (GET ou POST).
    [AllowAnonymous]
    [IgnoreAntiforgeryToken]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    [Route("Error")]
    public class ErrorController : Controller
    {
        private readonly ILogger<ErrorController> _logger;

        public ErrorController(ILogger<ErrorController> logger)
        {
            _logger = logger;
        }

        [Route("")]
        [Route("{statusCode:int}")]
        public IActionResult Index(int? statusCode = null)
        {
            var code = statusCode ?? 500;

            if (code >= 500)
            {
                var feature = HttpContext.Features.Get<IExceptionHandlerPathFeature>();
                if (feature is not null)
                {
                    _logger.LogError(feature.Error, "Erro não tratado em {Path}", feature.Path);
                }
            }

            Response.StatusCode = code;
            ViewData["StatusCode"] = code;
            ViewData["RequestId"] = Activity.Current?.Id ?? HttpContext.TraceIdentifier;

            return View("~/Views/Error/Index.cshtml");
        }
    }
}
