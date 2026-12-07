# DUO — Gestão financeira pessoal e compartilhada

**English overview:** Personal and shared finance management portfolio project, built with ASP.NET Core, Angular, PostgreSQL and Docker. Demonstration project; not a live financial service.

Projeto de portfólio de desenvolvimento full stack. O DUO explora a organização das finanças individuais e de casais, preservando a autonomia de cada participante.

> Projeto demonstrativo e experimental. O repositório não disponibiliza contas, credenciais, chaves de API, banco de produção ou acesso a dados reais. Não é um serviço financeiro ativo oferecido por este README.

## Funcionalidades

- Cadastro e autenticação com ASP.NET Core Identity e JWT.
- Carteiras, categorias, receitas, despesas e movimentações.
- Dashboard financeiro individual e compartilhado.
- Vínculo de casal por convite e gerenciamento de empréstimos entre parceiros.
- Histórico de devoluções, ajustes e perdão de valores.
- Interface Angular responsiva e arquitetura PWA.

O conteúdo da branch principal é um recorte do desenvolvimento; outras funcionalidades foram exploradas em branches separadas. O projeto não representa uma solução auditada para produção.

## Stack

| Camada | Tecnologias |
| --- | --- |
| Backend | C#, .NET 10, ASP.NET Core Web API |
| Persistência | Entity Framework Core, PostgreSQL |
| Frontend | Angular, TypeScript, SCSS |
| Segurança | ASP.NET Core Identity, JWT |
| Testes | xUnit |
| Infraestrutura | Docker |

## Arquitetura

```text
backend/
  Duo.Api             API, controllers e autenticação
  Duo.Application     Camada de aplicação
  Duo.Domain          Entidades e regras de domínio
  Duo.Infrastructure  Persistência e Identity
  Duo.Tests           Testes automatizados
frontend/             Aplicação Angular
```

## Execução local

Pré-requisitos: SDK .NET 10, Node.js compatível com o frontend, npm e uma instância PostgreSQL local exclusiva para desenvolvimento.

1. Clone o repositório e crie um banco de testes vazio.
2. Configure a conexão e uma chave JWT própria usando variáveis de ambiente ou .NET User Secrets. Consulte os nomes de configuração no código. Nunca use credenciais de produção.
3. Na pasta `backend`, execute:

```bash
dotnet restore
dotnet build
dotnet test
dotnet ef database update --project Duo.Infrastructure --startup-project Duo.Api
dotnet run --project Duo.Api --no-launch-profile --urls http://localhost:5256
```

O comando de migrations exige a ferramenta dotnet-ef compatível e deve ser executado exclusivamente contra o banco local de testes. Ajuste o proxy do Angular para a porta usada pela API.

4. Em outro terminal, na pasta `frontend`:

```bash
npm ci
npm run build
npm start -- --proxy-config proxy.conf.json
```

## Segurança e privacidade

O código de autenticação é mantido como demonstração técnica. Os valores de configuração devem ser provisionados localmente. Não compartilhe tokens, senhas, arquivos de chaves, dumps ou dados pessoais. As notas de implantação são exemplos e não concedem acesso a nenhum ambiente real.

## Status

Projeto de portfólio, sem compromisso de operação comercial. A evolução do produto está pausada.

## Autor

Igor Ribeiro Silvano — desenvolvimento de software full stack.

Todos os direitos reservados. A disponibilização do código para avaliação de portfólio não implica licença de redistribuição ou uso comercial.
