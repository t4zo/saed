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
        public async Task<IActionResult> R100()
        {
            var avaliacao = HttpContext.Session.Get<Avaliacao>(SessionConstants.Avaliacao);

            var respostas = await CarregarRespostasAsync(avaliacao.Id);
            var contador = new ContadorRespostas(respostas);

            var disciplinas = respostas.Select(x => x.Alternativa.Questao.Descritor.Tema.Disciplina).Distinct().ToList();

            var qtdTotalQuestoes = contador.Questoes();

            var r100ViewModel = new R100ViewModel
            {
                QtdTotalQuestoes = qtdTotalQuestoes
            };

            foreach (var disciplina in disciplinas)
            {
                var qtdAlunos = contador.Alunos();

                var qtdQuestoes = contador.Questoes(disciplinaId: disciplina.Id);

                var qtdRespostasCorretas = contador.Corretas(disciplinaId: disciplina.Id);

                r100ViewModel.ResultadoMunicipioViewModel.Add(new ResultadoMunicipioViewModel
                {
                    Disciplina = disciplina,
                    QtdQuestoesDisciplina = qtdQuestoes,
                    QtdRespostasCorretas = qtdRespostasCorretas,
                    QtdQuestoes = qtdQuestoes,
                    QtdAlunos = qtdAlunos
                });
            }

            return View(r100ViewModel);
        }
    }
}