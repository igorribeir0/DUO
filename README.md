# DUO

**Minha vida financeira. Nossa vida financeira.**

## Sobre o projeto

Criei o DUO com a proposta de tornar a organização financeira individual e a vida financeira a dois mais simples, intuitivas e transparentes.

A ideia surgiu da necessidade de ter um lugar para acompanhar minhas receitas, despesas, carteiras e empréstimos, inclusive aqueles pequenos valores compartilhados no dia a dia de um relacionamento. Quero transformar o DUO em um produto que as pessoas realmente tenham vontade de usar todos os dias, sem abrir mão da privacidade e da independência financeira de cada pessoa.

## Funcionalidades disponíveis na branch principal

- Cadastro e autenticação de usuários, com controles de segurança e recuperação de conta por e-mail (dependente da configuração do serviço de envio).
- Controle financeiro individual, carteiras, categorias, receitas e despesas.
- Extrato, transferências entre carteiras, ajustes de saldo e resumo mensal.
- Vinculação de casal por convite e configuração individual de compartilhamento de informações financeiras.
- Empréstimos entre parceiros, devoluções parciais e totais, perdão de valores e histórico de movimentações.
- Gerenciamento da conta, troca de senha e exportação dos próprios dados.

## Tecnologias e arquitetura

| Camada | Tecnologias |
| --- | --- |
| Backend | C#, .NET 10, ASP.NET Core Web API |
| Persistência | Entity Framework Core, PostgreSQL |
| Identidade | ASP.NET Core Identity, JWT |
| Frontend | Angular, TypeScript, HTML e SCSS |
| Testes | xUnit |
| Infraestrutura | Docker, Railway, GitHub |

Organizei o backend em projetos com responsabilidades separadas:

```text
DUO/
  backend/
    Duo.Domain/
    Duo.Application/
    Duo.Infrastructure/
    Duo.Api/
    Duo.Tests/
  frontend/
  README.md
```

## Desenvolvimento local

Pré-requisitos: SDK do .NET 10, Node.js e npm compatíveis com o projeto Angular, Git e um banco PostgreSQL de desenvolvimento.

As configurações de conexão e autenticação devem ser fornecidas de forma privada por variáveis de ambiente ou User Secrets. Não incluo senhas, tokens ou chaves reais no repositório.

### Backend

A partir da raiz do repositório, no PowerShell:

```powershell
cd backend
dotnet build
dotnet test
$env:ASPNETCORE_ENVIRONMENT = "Development"
dotnet run --project Duo.Api --no-launch-profile --urls "https://localhost:7043"
```

### Frontend

Em outro terminal, a partir da raiz:

```powershell
cd frontend
npm ci
npm start -- --proxy-config proxy.conf.json
```

Acesso local: http://localhost:4200.

Antes de trocar de branch, encerro os dois processos e verifico o estado do diretório com `git status`. Uso um banco de teste para validar novas funcionalidades e migrations.

## Segurança e privacidade

Uso ASP.NET Core Identity para armazenar hashes de senhas, validar credenciais e aplicar políticas de autenticação. Os endpoints financeiros precisam respeitar a identidade do usuário e as permissões de acesso ao casal. Os segredos de infraestrutura e autenticação ficam fora do Git.

Estou desenvolvendo uma área administrativa exclusiva do proprietário, inicialmente restrita ao ambiente local, com senha da conta, TOTP (Google Authenticator), sessão administrativa de curta duração e auditoria de operações. Não considero essa área pronta para publicação sem testes de autorização e revisão de segurança.

## Diário de desenvolvimento — 01/12/2026

Encerrei esta etapa com a exportação de dados integrada à branch principal (PR #13). Mantive os próximos módulos em branches independentes para testar cada mudança antes de integrar à aplicação principal.

| Módulo | Branch / Pull Request | Situação |
| --- | --- | --- |
| Cartões de crédito | [feature/credit-cards — #14](https://github.com/igorribeir0/DUO/pull/14) | Implementado em branch; falta gerar/revisar migration e testar |
| Personalização do perfil e do casal | [feature/duo-personalization — #15](https://github.com/igorribeir0/DUO/pull/15) | Implementado em branch; testes e armazenamento privado de fotos pendentes |
| DUO Admin local | [feature/secure-admin-local — #16](https://github.com/igorribeir0/DUO/pull/16) | Em configuração; revogação de sessões, desbloqueio e recuperação obrigatória implementados, ainda não testados |
| DUO Insights / Minha evolução | [feature/financial-insights — #17](https://github.com/igorribeir0/DUO/pull/17) | Implementado em branch; build e testes pendentes; sem migration |
| Metas e sonhos | [feature/financial-goals — #19](https://github.com/igorribeir0/DUO/pull/19) | Implementado em branch; migration, build e testes pendentes |

As funcionalidades acima ainda não estão integradas à main. Cada PR possui instruções de teste próprias na pasta frontend. A configuração do domínio, do envio de e-mails, dos backups e a prontidão da implantação pública ainda precisam de confirmação. Não considero o ambiente aberto ao público até concluir essas validações.

### Onde parei no DUO Admin

Cadastrei a chave no Google Authenticator, mas ainda não consegui identificar a conta correspondente ao OwnerUserId. A consulta realizada pelo ID não retornou registros. Preciso verificar se estou consultando o mesmo PostgreSQL usado pelo backend e se o identificador corresponde a uma conta de domínio ativa.

Para retomar, utilizo a branch administrativa:

```powershell
git fetch origin
git switch feature/secure-admin-local
git pull --ff-only origin feature/secure-admin-local
```

Se a branch ainda não existir localmente, uso `git switch --track origin/feature/secure-admin-local` no lugar do switch acima.

Na pasta backend, consulto exclusivamente as duas configurações não secretas necessárias ao diagnóstico, sem mostrar a chave TOTP:

```powershell
dotnet user-secrets list --project Duo.Api | Select-String '^Duo:Admin:(OwnerUserId|Enabled)\s*='
```

No banco utilizado pelo ambiente de desenvolvimento, identifico minha própria conta:

```sql
SELECT U."Id" AS "OwnerUserId", U."Name", A."Email", U."IsActive"
FROM "Users" U
INNER JOIN "AspNetUsers" A ON A."DomainUserId" = U."Id";
```

Caso o ID configurado esteja incorreto, ajusto apenas o identificador, na pasta backend:

```powershell
dotnet user-secrets set "Duo:Admin:OwnerUserId" "ID_DA_MINHA_CONTA" --project Duo.Api
```

Reinicio o backend em Development, faço login com a conta autorizada e acesso Minha conta > DUO Admin. Utilizo a senha atual dessa conta e o código de seis dígitos do Google Authenticator. O GUID não é uma credencial de login e não substitui a senha. Alterar somente o OwnerUserId não exige trocar a chave TOTP existente.

Preciso validar também a recusa de acesso por outras contas, códigos inválidos, expiração da sessão administrativa e auditoria. Não exponho a área administrativa local em um domínio público.

### Manutenção administrativa de contas

Adicionei revogação de sessões, desbloqueio e redefinição obrigatória de senha ao PR #16. Essas ações requerem uma sessão administrativa válida, justificativa e confirmação da conta. O titular define a nova senha através de link enviado ao e-mail confirmado. A senha anterior é invalidada e o envio pode precisar ser repetido se o provedor falhar. Não há senha recuperável nem autenticação como cliente pelo administrador.

Para testar somente em um banco isolado, posso habilitar a flag local `Duo:Admin:AllowAccountMaintenance` seguindo `frontend/ADMIN-SECURITY-TESTS.md`. A área administrativa continua bloqueada em produção. Não uso a base de clientes para testes.

## Próximas etapas

- Finalizar a configuração e testar o DUO Admin local.
- Validar os módulos de cartões, personalização e Insights e reconciliar alterações compartilhadas antes dos merges.
- Gerar e revisar a migration dos cartões em banco isolado; preparar backup e testar restauração antes de qualquer mudança no banco de produção.
- Validar metas financeiras pessoais e compartilhadas e o histórico de contribuições; gerar/revisar migration e integrar com as demais funcionalidades.
- Desenvolver contas a pagar e receber, despesas recorrentes e calendário financeiro.
- Evoluir a experiência do casal, relatórios e notificações.
- Confirmar domínio, HTTPS, envio de e-mails e demais requisitos de privacidade, segurança e publicação.

## Checklist para receber clientes

Antes de abrir o cadastro público, preciso concluir os seguintes pontos:

- [ ] Compilar e testar todos os PRs, validar conflitos e gerar migrations finais.
- [ ] Validar isolamento de dados entre usuários, casais atuais e antigos, autorização de todas as APIs e concorrência em operações financeiras.
- [ ] Realizar backup e restauração testados do PostgreSQL, incluindo chaves de proteção de dados e armazenamento privado de fotos.
- [ ] Confirmar domínio e HTTPS, configurar o provedor de e-mail e testar confirmação de conta e recuperação, inclusive após redeploy.
- [ ] Garantir proteção da origem e separar o plano administrativo da aplicação pública, com MFA, autorização independente e auditoria durável. A versão local não atende ainda a esse requisito.
- [ ] Definir procedimentos de suporte, incidentes, retenção e exclusão de dados, aviso de privacidade e termos de uso; revisar requisitos aplicáveis da LGPD antes da abertura.
- [ ] Implementar e testar contas a pagar/receber, recorrências e calendário; decidir escopo mínimo de lançamento e deixar recursos não validados fora da versão publicada.
- [ ] Testar instalação e usabilidade móvel, acessibilidade, monitoramento, alertas, capacidade e rollback.
- [ ] Realizar piloto controlado com contas de teste, corrigir falhas e somente então autorizar a abertura dos cadastros.

Ainda não executei os builds, migrations, deploys ou testes de integração dos novos PRs. Registro fechado no ambiente de produção até autorização e validação.

## Status

Projeto em desenvolvimento — evolução do MVP. Meu foco é construir uma aplicação confiável, agradável de usar e preparada para crescer de forma responsável.

## Direitos autorais

Todos os direitos reservados.
