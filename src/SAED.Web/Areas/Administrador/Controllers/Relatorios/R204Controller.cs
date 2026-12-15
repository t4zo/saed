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
        public async Task<IActionResult> R204()
        {
            var avaliacao = HttpContext.Session.Get<Avaliacao>(SessionConstants.Avaliacao);

            var respostas = await CarregarRespostasAsync(avaliacao.Id);
            var contador = new ContadorRespostas(respostas);

            var temas = respostas.Select(x => x.Alternativa.Questao.Descritor.Tema).Distinct().ToList();
            var escolas = respostas.Select(x => x.Aluno.Turma.Sala.Escola).Distinct().ToList();

            var qtdTotalQuestoes = contador.Questoes();

            var r204ViewModel = new R204ViewModel
            {
                QtdTotalQuestoes = qtdTotalQuestoes
            };

            var escolasViewModel = new List<EscolaViewModel>();
            var temasViewModel = new List<TemaViewModel>();
            foreach (var escola in escolas)
            {
                foreach (var tema in temas)
                {
                    var qtdAlunos = contador.Alunos(escolaId: escola.Id);

                    var qtdQuestoes = contador.Questoes(temaId: tema.Id);

                    var qtdRespostasCorretas = contador.Corretas(escolaId: escola.Id, temaId: tema.Id);

                    var escolaViewModel = new EscolaViewModel
                    {
                        Escola = escola,
                        Tema = tema,
                        QtdAlunos = qtdAlunos
                    };
                    escolasViewModel.Add(escolaViewModel);

                    var temaViewModel = new TemaViewModel
                    {
                        Tema = tema,
                        Escola = escola,
                        QtdQuestoes = qtdQuestoes,
                        QtdRespostasCorretas = qtdRespostasCorretas
                    };
                    temasViewModel.Add(temaViewModel);

                    r204ViewModel.ResultadoEscolasViewModel.Add(new ResultadoEscolaViewModel
                    {
                        EscolaViewModel = escolaViewModel,
                        TemaViewModel = temaViewModel
                    });
                }
            }

            r204ViewModel.EscolasViewModel = escolasViewModel;
            r204ViewModel.TemasViewModel = temasViewModel;

            return View(r204ViewModel);
        }
    }
}