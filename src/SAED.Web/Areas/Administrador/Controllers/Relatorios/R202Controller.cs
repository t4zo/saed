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
        [RequerSelecao]
        public async Task<IActionResult> R202()
        {
            var avaliacao = HttpContext.Session.Get<Avaliacao>(SessionConstants.Avaliacao);

            var respostas = await CarregarRespostasAsync(avaliacao.Id);
            var contador = new ContadorRespostas(respostas);

            var temas = respostas.Select(x => x.Alternativa.Questao.Descritor.Tema).Distinct().ToList();
            var distritos = respostas.Select(x => x.Aluno.Turma.Sala.Escola.Distrito).Distinct().ToList();

            var qtdTotalQuestoes = contador.Questoes();

            var r202ViewModel = new R202ViewModel
            {
                QtdTotalQuestoes = qtdTotalQuestoes
            };

            var distritosViewModel = new List<DistritoViewModel>();
            var temasViewModel = new List<TemaViewModel>();
            foreach (var distrito in distritos)
            {
                foreach (var tema in temas)
                {
                    var qtdAlunos = contador.Alunos(distritoId: distrito.Id);

                    var qtdQuestoes = contador.Questoes(temaId: tema.Id);

                    var qtdRespostasCorretas = contador.Corretas(distritoId: distrito.Id, temaId: tema.Id);

                    var distritoViewModel = new DistritoViewModel
                    {
                        Distrito = distrito,
                        Tema = tema,
                        QtdAlunos = qtdAlunos
                    };
                    distritosViewModel.Add(distritoViewModel);

                    var temaViewModel = new TemaViewModel
                    {
                        Tema = tema,
                        Distrito = distrito,
                        QtdQuestoes = qtdQuestoes,
                        QtdRespostasCorretas = qtdRespostasCorretas
                    };
                    temasViewModel.Add(temaViewModel);

                    r202ViewModel.ResultadoDistritosViewModel.Add(new ResultadoDistritoViewModel
                    {
                        DistritoViewModel = distritoViewModel,
                        TemaViewModel = temaViewModel
                    });
                }
            }

            r202ViewModel.DistritosViewModel = distritosViewModel;
            r202ViewModel.TemasViewModel = temasViewModel;

            return View(r202ViewModel);
        }
    }
}