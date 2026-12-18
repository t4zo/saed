// Duas listas (disponíveis e escolhidas) para escolher grupos e permissões.
// Marcação gerada pela partial _ListaDupla.cshtml; as opções já vêm do servidor.
export function iniciarListasDuplas() {
    for (const lista of document.querySelectorAll("[data-lista-dupla]")) {
        const disponiveis = lista.querySelector("[data-disponiveis]");
        const escolhidas = lista.querySelector("[data-escolhidas]");

        const visiveis = (select, soSelecionadas) =>
            [...select.options].filter((o) => !o.hidden && (!soSelecionadas || o.selected));

        const mover = (de, para, soSelecionadas) => {
            const opcoes = visiveis(de, soSelecionadas);
            for (const opcao of opcoes) {
                opcao.selected = false;
                para.append(opcao);
            }
            ordenar(para);
            filtrar(para);
            anunciar(lista, opcoes.length, para === escolhidas);
        };

        lista.addEventListener("click", (e) => {
            const acao = e.target.closest("[data-acao]")?.dataset.acao;
            if (!acao) return;
            e.preventDefault();
            if (acao === "adicionar") mover(disponiveis, escolhidas, true);
            if (acao === "adicionar-todos") mover(disponiveis, escolhidas, false);
            if (acao === "remover") mover(escolhidas, disponiveis, true);
            if (acao === "remover-todos") mover(escolhidas, disponiveis, false);
        });

        disponiveis.addEventListener("dblclick", () => mover(disponiveis, escolhidas, true));
        escolhidas.addEventListener("dblclick", () => mover(escolhidas, disponiveis, true));

        // Enter na lista também move os itens selecionados (uso pelo teclado).
        disponiveis.addEventListener("keydown", (e) => {
            if (e.key === "Enter") {
                e.preventDefault();
                mover(disponiveis, escolhidas, true);
            }
        });
        escolhidas.addEventListener("keydown", (e) => {
            if (e.key === "Enter") {
                e.preventDefault();
                mover(escolhidas, disponiveis, true);
            }
        });

        for (const busca of lista.querySelectorAll("[data-filtrar]")) {
            busca.addEventListener("input", () => filtrar(lista.querySelector(busca.dataset.filtrar)));
        }

        // Só as opções selecionadas de um <select multiple> são enviadas: marca todas as escolhidas.
        lista.closest("form")?.addEventListener("submit", () => {
            for (const opcao of escolhidas.options) opcao.selected = true;
        });

        function filtrar(select) {
            const busca = lista.querySelector(`[data-filtrar="#${select.id}"]`);
            const termo = (busca?.value ?? "").trim().toLocaleLowerCase("pt-BR");
            for (const opcao of select.options) {
                opcao.hidden = termo !== "" && !opcao.text.toLocaleLowerCase("pt-BR").includes(termo);
            }
        }
    }
}

function ordenar(select) {
    const opcoes = [...select.options].sort((a, b) => a.text.localeCompare(b.text, "pt-BR"));
    select.append(...opcoes);
}

function anunciar(lista, quantidade, adicionou) {
    const aviso = lista.querySelector("[data-aviso]");
    if (aviso && quantidade > 0) {
        aviso.textContent = `${quantidade} ${quantidade === 1 ? "item" : "itens"} ${adicionou ? "adicionado(s)" : "removido(s)"}.`;
    }
}
