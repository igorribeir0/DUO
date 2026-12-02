# DUO

Minha vida financeira. Nossa vida financeira.

Plataforma de organização financeira individual e compartilhada. Cada pessoa mantém conta própria e escolhe o que compartilha com o parceiro.

## Funcionalidades da release candidata

- Dashboard, receitas, despesas, categorias, carteiras e transferências.
- Convite de casal, painel compartilhado e encerramento do vínculo.
- Empréstimos, devoluções, perdões e histórico de operações.
- Cartões, compras parceladas, faturas, contas a pagar/receber e calendário.
- Metas pessoais e compartilhadas, orçamentos, alertas e evolução financeira.
- Relatórios, Excel, impressão/PDF pelo navegador e exportação dos dados da conta.
- Fotos privadas, personalização e interface PWA para celular.
- Cadastro, verificação de e-mail, recuperação de senha, suporte e solicitação de exclusão.
- Administração restrita, cortesias e integração de assinatura preparada, não ativa.
- Lembretes opcionais por e-mail, sujeitos à configuração e validação do provedor.

## Modelo comercial

Não existe plano Free. Individual é uma conta; Casal são duas contas independentes com desconto. O proprietário pode conceder passes de cortesia revogáveis, com validade definida ou permanente. O vínculo financeiro não depende do vínculo de cobrança. A fase piloto não é um plano comercial gratuito.

## Stack e estrutura

.NET 10, ASP.NET Core, EF Core, Identity, PostgreSQL, Angular, PWA, xUnit, Docker e Railway.

- `backend/Duo.Api`: API e hospedagem do frontend.
- `backend/Duo.Application`, `Duo.Domain`, `Duo.Infrastructure`: aplicação, domínio e persistência.
- `backend/Duo.Tests`: testes automatizados.
- `frontend`: aplicativo Angular.
- `deploy`: instruções operacionais.
- `scripts/ci-smoke.py`: regressão HTTP em banco descartável.

## Validação

Use um banco PostgreSQL de desenvolvimento separado, configurações locais e segredos fora do Git. Nunca use o banco de produção para testes.

```bash
cd backend
dotnet build Duo.Api/Duo.Api.csproj
dotnet test Duo.Tests/Duo.Tests.csproj
dotnet ef database update --project Duo.Infrastructure --startup-project Duo.Api
cd ../frontend
npm ci
npm run build
```

A workflow [release-validation](.github/workflows/release-validation.yml) valida a release em PostgreSQL descartável. Acompanhe o resultado do commit atual; código versionado não significa testes aprovados.

## Estado de lançamento

Release candidata em `release/public-pilot-v1` ([PR #23](https://github.com/igorribeir0/DUO/pull/23)). A produção usa `main`, não esta branch. Não promover sem backup/restauração comprovados, CI verde e revisão dos gates.

- [Operação pré-pagamento](deploy/PREPAYMENT-OPERATIONS.md)
- [Gate de lançamento e backup](deploy/PUBLIC-LAUNCH.md)
- [Assinaturas e Stripe](deploy/MEMBERSHIP.md)
- [Admin online e Cloudflare Access](deploy/ONLINE-ADMIN.md)
- [Revisão jurídica](deploy/LEGAL-REVIEW.md)

Manter cobrança real, admin online e cadastro comercial desativados até seus respectivos gates. Não publicar chaves, dumps, tokens ou credenciais.

Todos os direitos reservados.
