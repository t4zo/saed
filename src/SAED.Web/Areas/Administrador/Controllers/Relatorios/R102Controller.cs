using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SAED.Core.Constants;
using SAED.Core.Entities;
using SAED.Web.Areas.Administrador.ViewModels.Relatorios;
using SAED.Web.Extensions;
using SAED.Web.Filters;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace SAED.Web.Areas.Administrador.Controllers
{
    public partial class RelatoriosController
    {
        //[HttpGet("[area]/[controller]/r102")]
        //public async Task<IActionResult> R102ConsolidadoporDistrito()
        [RequerSelecao]
        public async Task<IActionResult> R102()
        {
            var avaliacao = HttpContext.Session.Get<Avaliacao>(SessionConstants.Avaliacao);

            var respostas = await CarregarRespostasAsync(avaliacao.Id);
            var contador = new ContadorRespostas(respostas);

            var disciplinas = respostas.Select(x => x.Alternativa.Questao.Descritor.Tema.Disciplina).Distinct().ToList();
            var distritos = respostas.Select(x => x.Aluno.Turma.Sala.Escola.Distrito).Distinct().ToList();

            var qtdTotalQuestoes = contador.Questoes();

            var r102ViewModel = new R102ViewModel
            {
                QtdTotalQuestoes = qtdTotalQuestoes
            };

            var distritosViewModel = new List<DistritoViewModel>();
            var disciplinasViewModel = new List<DisciplinaViewModel>();
            foreach (var distrito in distritos)
            {
                foreach (var disciplina in disciplinas)
                {
                    var qtdAlunos = contador.Alunos(distritoId: distrito.Id);

                    var qtdQuestoes = contador.Questoes(disciplinaId: disciplina.Id);

                    var qtdRespostasCorretas = contador.Corretas(distritoId: distrito.Id, disciplinaId: disciplina.Id);

                    var distritoViewModel = new DistritoViewModel
                    {
                        Distrito = distrito,
                        Disciplina = disciplina,
                        QtdAlunos = qtdAlunos
                    };
                    distritosViewModel.Add(distritoViewModel);

                    var disciplinaViewModel = new DisciplinaViewModel
                    {
                        Disciplina = disciplina,
                        Distrito = distrito,
                        QtdQuestoes = qtdQuestoes,
                        QtdRespostasCorretas = qtdRespostasCorretas
                    };
                    disciplinasViewModel.Add(disciplinaViewModel);

                    r102ViewModel.ResultadoDistritosViewModel.Add(new ResultadoDistritoViewModel
                    {
                        DistritoViewModel = distritoViewModel,
                        DisciplinaViewModel = disciplinaViewModel
                    });
                }
            }

            r102ViewModel.DistritosViewModel = distritosViewModel;
            r102ViewModel.DisciplinasViewModel = disciplinasViewModel;

            return View(r102ViewModel);
        }
    }
}