using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SAED.Core.Constants;
using SAED.Core.Entities;
using SAED.Web.Areas.Administrador.ViewModels.Relatorios;
using SAED.Web.Extensions;
using SAED.Web.Filters;
using System.Linq;
using System.Threading.Tasks;

namespace SAED.Web.Areas.Administrador.Controllers
{
    public partial class RelatoriosController
    {
        [RequerSelecao]
        public async Task<IActionResult> R300()
        {
            var avaliacao = HttpContext.Session.Get<Avaliacao>(SessionConstants.Avaliacao);

            var respostas = await CarregarRespostasAsync(avaliacao.Id);
            var contador = new ContadorRespostas(respostas);

            var descritores = respostas.Select(x => x.Alternativa.Questao.Descritor).Distinct().ToList();

            var qtdTotalQuestoes = contador.Questoes();

            var r300ViewModel = new R300ViewModel
            {
                QtdTotalQuestoes = qtdTotalQuestoes
            };

            foreach (var descritor in descritores)
            {
                var qtdAlunos = contador.Alunos();

                var qtdQuestoes = contador.Questoes(descritorId: descritor.Id);

                var qtdRespostasCorretas = contador.Corretas(descritorId: descritor.Id);

                r300ViewModel.ResultadoMunicipioViewModel.Add(new ResultadoMunicipioViewModel
                {
                    Descritor = descritor,
                    QtdQuestoesDisciplina = qtdQuestoes,
                    QtdRespostasCorretas = qtdRespostasCorretas,
                    QtdQuestoes = qtdQuestoes,
                    QtdAlunos = qtdAlunos
                });
            }

            return View(r300ViewModel);
        }
    }
}