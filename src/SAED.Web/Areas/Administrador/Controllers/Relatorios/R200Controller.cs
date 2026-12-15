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
        public async Task<IActionResult> R200()
        {
            var avaliacao = HttpContext.Session.Get<Avaliacao>(SessionConstants.Avaliacao);

            var respostas = await CarregarRespostasAsync(avaliacao.Id);
            var contador = new ContadorRespostas(respostas);

            var disciplinas = respostas.Select(x => x.Alternativa.Questao.Descritor.Tema.Disciplina).Distinct().ToList();
            var temas = respostas.Select(x => x.Alternativa.Questao.Descritor.Tema).Distinct().ToList();

            var qtdTotalQuestoes = contador.Questoes();

            var r200ViewModel = new R200ViewModel
            {
                QtdTotalQuestoes = qtdTotalQuestoes
            };

            foreach (var tema in temas)
            {
                var qtdAlunos = contador.Alunos();

                var qtdQuestoes = contador.Questoes(temaId: tema.Id);

                var qtdRespostasCorretas = contador.Corretas(temaId: tema.Id);

                r200ViewModel.ResultadoMunicipioViewModel.Add(new ResultadoMunicipioViewModel
                {
                    Tema = tema,
                    QtdQuestoesTema = qtdQuestoes,
                    QtdRespostasCorretas = qtdRespostasCorretas,
                    QtdQuestoes = qtdQuestoes,
                    QtdAlunos = qtdAlunos
                });
            }

            return View(r200ViewModel);
        }
    }
}