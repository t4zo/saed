# SAED

Sistema de Avaliação Educacional: cadastro de avaliações, aplicação das provas pelos aplicadores e relatórios de
resultado por município, distrito, escola, etapa, turma e aluno.

- **Stack:** ASP.NET Core MVC e Razor Pages (.NET 10), EF Core com PostgreSQL e ASP.NET Core Identity com
  permissões por papel.
- **Produção:** https://saed.taciosc.com

## Estrutura

| Pasta | Conteúdo |
| --- | --- |
| `src/SAED.Web` | Aplicação web. Áreas `Administrador`, `Aplicador`, `Api` e `Identity` |
| `src/SAED.Core` | Entidades, constantes (papéis e permissões) e interfaces |
| `src/SAED.Persistence` | `ApplicationDbContext`, configurações do EF Core e migrations |
| `tests/UnitTests` | Testes unitários |
| `tests/IntegrationTests` | Testes de integração: a aplicação inteira contra um PostgreSQL real |

## Rodando localmente

Pré-requisitos: [.NET SDK 10](https://dotnet.microsoft.com/download), [Node.js 22](https://nodejs.org) e Docker.

1. Suba o PostgreSQL:

   ```bash
   docker compose up -d db
   ```

2. Gere o front-end (JavaScript e CSS em `src/SAED.Web/Assets`, empacotados pelo esbuild em `wwwroot/dist`):

   ```bash
   cd src/SAED.Web && npm ci && npm run build && cd ../..
   ```

   Enquanto mexe em `Assets`, `npm run watch` refaz o pacote a cada alteração.

3. Rode a aplicação:

   ```bash
   dotnet run --project src/SAED.Web
   ```

   Na primeira execução, as migrations criam o banco. Em Development, o seed cria os usuários de demonstração
   (listados em `src/SAED.Web/appsettings.Development.json`) e uma avaliação de exemplo com escolas, turmas e
   alunos fictícios.

Para rodar tudo em contêineres, com a mesma imagem usada em produção, use `docker compose up --build`. A aplicação
fica em http://localhost:8080.

## Configuração

Tudo pode ser definido por variável de ambiente, usando `__` no lugar de `:`.

| Variável | Para que serve |
| --- | --- |
| `ConnectionStrings__DefaultConnection` | Conexão com o PostgreSQL |
| `ASPNETCORE_ENVIRONMENT` | `Production` (padrão na imagem) ou `Development` (cria os dados de demonstração) |
| `AppOptions__Users__0__UserName`, `__Email`, `__Password`, `__Roles__0` | Usuários criados no seed, se ainda não existirem. Em produção não há usuário padrão |
| `ForwardedHeaders__KnownNetworks` | Redes (CIDR, separadas por vírgula) do proxy reverso confiável. Padrão: `10.0.1.0/24` |
| `Database__MigrateOnStartup` | `false` para não aplicar as migrations ao iniciar. Padrão: `true` |

Papéis: `Superuser`, `Administrador`, `Diretor`, `Aplicador` e `Aluno`. As permissões padrão de cada papel ficam em
`src/SAED.Web/Extensions/RolesExtensions.cs`: a cada início, papéis que faltam são criados e o `Superuser` recebe as
permissões novas; as permissões de papéis que já existem não são alteradas.

## Funcionalidades

- **Aplicação da prova:** cada resposta é gravada no banco assim que o aplicador confirma a questão
  (`RespostasEmAndamento`). Se a sessão cair, o aluno aparece como "prova em andamento" e a prova continua de onde
  parou. Ao concluir, as respostas passam para `RespostaAlunos` (a tabela dos relatórios) numa única transação.
- **Importação de alunos** (Alunos › Importar planilha): CSV com as colunas `escola`, `etapa`, `turma`, `sala`
  (opcional), `nome`, `nascimento` e `cpf`, em UTF-8 ou no Windows-1252 do Excel, separado por `;` ou `,`. A tela
  mostra a prévia com o erro de cada linha e só grava na confirmação, tudo ou nada. Cada aluno ganha uma conta de
  acesso como no cadastro manual (usuário e senha iguais ao CPF). Até 1000 linhas por arquivo.
- **Auditoria** (Segurança › Auditoria, permissão `Permissions.Auditoria.View`, só do `Superuser` por padrão):
  quem criou, alterou ou removeu cada registro, com os valores antes e depois. Registra só alterações feitas por
  usuários logados; CPFs aparecem mascarados e senhas e tokens não são gravados.
- **Evolução entre avaliações** (Relatórios): taxa de acerto por disciplina, tema ou descritor em cada avaliação e
  a variação entre a primeira e a última, no município, numa escola, turma ou aluno.
- **Perfil de diretor:** um usuário vinculado a escolas (campo Escolas na tela de usuários) só vê dados delas no
  painel, nos relatórios, na evolução e na lista de alunos. Sem vínculo, vê o município inteiro. O papel `Diretor`
  já vem com as permissões de consulta (painel, relatórios, avaliações e alunos).

## Testes

```bash
dotnet test
```

Os testes de integração precisam de um PostgreSQL. Por padrão usam o do `docker compose up -d db`. Para usar
outro servidor, defina `SAED_TEST_POSTGRES` com a conexão, sem `Database`. Cada execução cria um banco temporário e
o apaga no fim.

```bash
SAED_TEST_POSTGRES="Host=localhost;Port=5432;Username=postgres;Password=postgres" dotnet test
```

A formatação é verificada no CI. Para corrigir localmente:

```bash
dotnet format whitespace SAED.sln
```

## Migrations

```bash
cd src/SAED.Web
dotnet tool restore
dotnet ef migrations add NomeDaMigration --project ../SAED.Persistence
```

A aplicação aplica as migrations pendentes ao iniciar. Se algo falhar, ela encerra com erro em vez de subir com o
banco inconsistente.

## Front-end

Sem JavaScript nem CSS dentro das views: a política de segurança (CSP) só aceita scripts servidos pelo próprio
site. Os comportamentos são ligados por atributos `data-*`, descritos no início de cada arquivo em
`src/SAED.Web/Assets/js`:

- `app.js`: em todas as páginas. UIkit, tabelas (`simple-datatables`), listas de escolha dupla, campos em cascata
  (`data-cascata-url`), confirmação antes de remover (`data-confirmar`), máscara de CPF e outros.
- `editor.js`: só nas telas de questões. Editor Quill.

As fontes também são servidas pelo site (pacotes `@fontsource`).

## CI/CD e deploy

O workflow `.github/workflows/ci-cd.yml` roda em todo push e pull request:

1. **Build e testes:** build, verificação de formatação, testes unitários e de integração (com um PostgreSQL de
   serviço) e resumo da cobertura.
2. **Segurança:** falha se houver pacote NuGet com vulnerabilidade conhecida, pacote npm com vulnerabilidade
   alta ou crítica, ou segredo no código (gitleaks).
3. **Imagem Docker:** build da imagem. Na `main`, também a publica em `ghcr.io/t4zo/saed`.
4. **Deploy (só na `main`):** dispara o webhook do Dokploy, espera `https://saed.taciosc.com/version.txt` servir o
   commit publicado e confere a página inicial e os cabeçalhos de segurança.

Também rodam o CodeQL (`.github/workflows/codeql.yml`) e o Dependabot (`.github/dependabot.yml`).

Health checks: `/health/live` (o processo responde) e `/health/ready` (também alcança o banco).
