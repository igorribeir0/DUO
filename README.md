# DUO — organização financeira pessoal e a dois

Projeto de portfólio Full Stack para administração de finanças individuais e compartilhadas. Cada usuário tem sua própria conta e escolhe o que compartilhar.

## Funcionalidades

- Dashboard, receitas, despesas, categorias, carteiras e transferências.
- Convites de casal, painel compartilhado e encerramento do vínculo.
- Empréstimos, devoluções, perdões e histórico.
- Cartões, compras parceladas, faturas, contas a pagar e receber, calendário.
- Metas, orçamento, planejamento e indicadores financeiros.
- Relatórios, exportação de dados, personalização e interface PWA.
- Autenticação com ASP.NET Identity, JWT, verificação de e-mail e recuperação de senha.
- Administração restrita e infraestrutura de assinatura preparada, sem cobrança habilitada por esta cópia.

## Tecnologias

.NET 10, C#, ASP.NET Core, EF Core, PostgreSQL, Angular, TypeScript, xUnit e Docker.

## Estrutura

- `backend/Duo.Api`: API REST.
- `backend/Duo.Domain`: entidades e regras de domínio.
- `backend/Duo.Application`: camada de aplicação.
- `backend/Duo.Infrastructure`: persistência e Identity.
- `backend/Duo.Tests`: testes automatizados.
- `frontend`: aplicação Angular.
- `scripts`: scripts de desenvolvimento e validação.

## Executar localmente

Requisitos: SDK .NET 10, Node.js 24 e PostgreSQL de desenvolvimento. Configure a conexão do banco e uma chave JWT forte com variáveis de ambiente ou .NET User Secrets. Use somente valores locais e dados fictícios.

```bash
cd backend
dotnet build Duo.Api/Duo.Api.csproj
dotnet test Duo.Tests/Duo.Tests.csproj
dotnet ef database update --project Duo.Infrastructure --startup-project Duo.Api
dotnet run --project Duo.Api
```

Em outro terminal:

```bash
cd frontend
npm ci
npm start
```

Confira a porta do backend no proxy de desenvolvimento. Configure integrações opcionais separadamente; mantenha cobrança real e administração online desativadas. Esta versão de portfólio não inclui dados reais, backups ou configuração do ambiente hospedado. O endereço administrativo de exemplo não identifica um serviço ativo.

## Segurança

Não publique chaves, tokens, senhas, arquivos de ambiente, volumes ou dados de usuários. Execute uma auditoria de segredos e revise o conteúdo antes de tornar qualquer repositório público. Os testes desta cópia precisam ser executados no ambiente local; a preparação não equivale a auditoria independente.

Todos os direitos reservados.
