# DUO Admin — piloto local, NÃO publicar

## Escopo desta entrega
A branch parte da main depois do PR #13. PRs #14 (cartões) e #15 (personalização) permanecem separados; integrar com revisão de conflitos, especialmente Program.cs e duo-shell. Não há migration nesta etapa. Não faça merge/deploy antes dos testes.

Área em Minha conta > DUO Admin, visível somente ao proprietário configurado. Não existe rota pública /admin; APIs /api/admin/* exigem política server-side. Environment Development, flag Duo:Admin:Enabled, owner GUID e chave TOTP válida, conexão loopback e Host local são requisitos simultâneos. Normal JWT válido (stamp e jti), senha atual e TOTP RFC 6238 são necessários para gerar sessão administrativa opaca de 256 bits. Token mantido na memória do navegador, servidor armazena só hash, ligado ao JWT jti/stamp, expira em cinco minutos sem renovação, uma sessão por instância, revogação no lock. Cinco tentativas em cinco minutos, TOTP não reutilizado na mesma instância, limite de requisições. Reiniciar processo invalida sessões, mas reinicia contador e replay guard. Use somente localhost. Não exponha servidor Angular ou API com túnel, rede pública ou proxy externo.

Consultas EF parametrizadas, projeções explícitas, paginação 25 por página, busca nome/e-mail, métricas agregadas, diagnóstico da conta (estado, e-mail confirmado, bloqueio, contadores e quantidades de registros), envio de recuperação apenas ao e-mail cadastrado. Não consulta senhas originais, hashes, tokens, stamps, chaves, fotos, saldos, transações detalhadas nem dados de terceiros indiscriminadamente. Não permite redefinir senha manualmente, impersonação, desbloquear à força, confirmar e-mail, editar saldos ou executar SQL arbitrário. Reset padrão do cliente limpa bloqueio após comprovar acesso ao e-mail. A recuperação precisa de Resend configurado; não enviar mensagens reais durante teste. Não usar a conta proprietária como cliente para teste de reset.

Auditoria local em %LOCALAPPDATA%/DUO/admin-audit/events.jsonl, fora do Git e wwwroot; inclui timestamp, ator, ação, alvo/motivo e IDs de usuários retornados em busca. Não registra senha, TOTP, token, link de recuperação, corpo da busca ou conteúdo financeiro. Motivo deve ser número de chamado/justificativa sem PII. Arquivo de até 10 MiB; operações bloqueadas se não for possível registrar. Não é imutável frente a operador do host. Ações externas podem concluir mesmo se auditoria final falhar; conferir provedor antes de repetir. Não use em produção.

## Testar
1. Na raiz do repo: git fetch origin; git switch --track origin/feature/secure-admin-local (se já existir use git switch feature/secure-admin-local; git pull).
2. Backend: dotnet build; dotnet test; iniciar em Development na URL https://localhost:7043. Frontend npm run build e npm start -- --proxy-config proxy.conf.json. Usar banco de TESTE isolado e contas fictícias.
3. Entrar com sua conta de teste. Minha conta mostra seu identificador (GUID). Copie só o próprio GUID. Pare API. Na raiz, execute .\scripts\setup-local-admin.ps1 (se política bloquear, powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\setup-local-admin.ps1 — somente este script revisado). O script pede GUID, gera chave aleatória, salva em user-secrets, mostra chave manual. No autenticador (TOTP 6 dígitos, 30 segundos), cadastre localmente. NÃO compartilhe chave/QR/códigos nem prints. Reinicie a API, entre novamente, abra Minha conta > DUO Admin. User-secrets não são cofre de produção; proteção depende da conta e máquina local.
4. Teste senha correta + TOTP válido. TOTP repetido, senha errada, código inválido, outro usuário, JWT ausente, jti diferente, token admin ausente/falso, expiração após 5 min, lock/logout e restart devem negar acesso. Não exceder tentativas na conta proprietária. Teste Production com flags configuradas em ambiente de teste: deve negar. Acesso direto /admin não concede dados. Teste API diretamente com JWT de cliente comum; 401/403; todas as rotas admin.
5. Pesquise nome/e-mail, vazio, aspas, %, _, payloads de SQL injection inofensivos e strings muito longas. Nenhum SQL arbitrário; conferir paginação, escopo e ausência de segredos. Teste motivo vazio e falha de auditoria (diretório inacessível) em ambiente de teste.
6. Confira o arquivo de auditoria local e IDs da consulta. Verifique que não há segredo nos logs nem no payload. Teste status do email sem configurá-lo; não envie a clientes reais. Testar envio somente para conta fictícia controlada e provedor de teste quando disponível. Revise acessibilidade, desktop e celular.
7. Para desativar localmente: dotnet user-secrets set Duo:Admin:Enabled false --project backend/Duo.Api e reinicie. Rotacionar chave executando o script local novamente. 
8. Build/teste não executados pelo assistente. Não há deploy, alterações de banco ou secrets de produção.

## Requisitos de produção, ainda pendentes
Admin separado do DUO público (origem distinta, Cloudflare Access/Zero Trust com allowlist de uma única identidade, preferir passkey/hardware key; validação server-side da assinatura/issuer/audience/exp do JWT do proxy e vinculação à identidade interna; origem direta Railway não pode contornar). Não basta esconder /admin, subdomínio, IP ou confiar em headers. Autenticação administrativa independente, MFA resistente a phishing, chave de recuperação protegida, gestão de sessões, segredo e rotação; nunca usar chave TOTP local em produção.
Auditoria durável e segregada, logs append-only com retenção definida, alertas, rate limit distribuído, proteção XSS/CSP/CSRF quando aplicável, dependências atualizadas, controle de acesso a consultas por chamado e mínimo privilégio, conta DB de leitura para consultas, processo separado de suporte, revisões de autorização/IDOR, testes automatizados de segurança, backup e restore verificados, revisão independente. Consentimento/base legal, transparência, minimização e retenção LGPD; não guardar "tudo" indiscriminadamente. Nenhuma garantia de invulnerabilidade.

## Account maintenance (local test database only)

The maintenance endpoints are opt-in: from backend, run
`dotnet user-secrets set "Duo:Admin:AllowAccountMaintenance" "true" --project Duo.Api`
ONLY with an isolated database and a test mail recipient you control. Restart the API.
Owner policy, five-minute administrative session, reason, target confirmation, audit
and allowed-operation whitelist are checked on the server. No credentials are exposed.
Self maintenance, inactive users and accounts with user 2FA are excluded.

- Revoke sessions: log in as the test user in a different browser; revoke as owner,
  check old JWT gets 401, then sign in again using the same password.
- Unlock: create a lockout through test failures; unlock and verify failed count
  and lockout end are cleared, without changing the password.
- Require new password: email service must be ready and target email confirmed.
  Old password and existing sessions must stop working after commit; user sets a
  fresh password with the normal emailed token, replay fails, old password fails.
  Do not use real customer accounts. If delivery fails after commit, account remains
  in recovery-required state; resend the ordinary recovery link. Test the failure,
  retry, audit and UI notification. No provider delivery guarantee.
- Reject maintenance with feature flag off, missing owner token, wrong target
  confirmation, invalid operation, owner as target, 2FA target, unavailable audit,
  unverified email or unavailable mail on reset. Verify failed preconditions do
  not change credentials. Concurrent writes must be rejected by Identity concurrency.
- Disable the flag after tests. This is not a production admin control plane.
  Review Identity behavior, concurrency, audit durability and user notifications
  before production rollout. No build or integration test has been run by assistant.
