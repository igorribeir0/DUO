# DUO — release de contas públicas

## Implementado nesta branch
Cadastro público bloqueado por padrão em produção. Só libera quando Duo:AllowRegistration=true, Duo:RequireVerifiedEmail=true e a integração de e-mail está configurada. Cadastro com senha de 12 caracteres e confirmação de senha no frontend. Confirmação de e-mail exige a senha usada no cadastro e token de Identity. Recuperação via caixa de e-mail inclusive para conta não confirmada, com revogação dos JWTs anteriores por SecurityStamp. Token de email/reset expira em 30 min; reset usa token de finalidade específica e troca o stamp. Perfil e mudança de senha. Mensagens genéricas para pedidos de recuperação/reenvio. Limite de e-mails por conta e global em memória para uma réplica. Links no fragmento da URL e limpeza do fragmento no frontend; não registrar corpo de requisições ou tokens. Sem alteração de esquema.

## Configurar antes de abrir cadastros
1. Fazer backup verificável do PostgreSQL (pg_dump/pg_restore em ambiente separado; Railway backups automáticos indisponíveis no plano atual). Usar somente contas e dados fictícios até validar. Não imprimir credenciais.
2. Criar conta Resend e verificar domínio próprio de envio (SPF/DKIM conforme painel). Desabilitar tracking de cliques/abertura para mensagens de autenticação. API docs https://resend.com/docs/api-reference/emails/send-email e https://resend.com/docs/dashboard/domains/introduction .
3. Criar volume privado para **DUO App** (não reutilizar volume do Postgres). Caminho sugerido /data/keys; conferir escrita pelo usuário não-root do container. Persistir e proteger o key ring; backup seguro/restrito. A configuração não prova a persistência ou permissão do volume por si só. Uma réplica neste piloto; nunca publicar ou compartilhar arquivos de chaves.
4. Configurar variáveis sem revelar valores:
   - DataProtection__KeyPath=/data/keys
   - Duo__PublicUrl=https://duo-app-production-5b53363c.up.railway.app
   - Email__ApiKey=<chave Resend de envio restrita ao domínio>
   - Email__From=<remetente verificado>
   - Duo__EmailEnabled=true
   - Duo__AllowRegistration=false (manter fechado durante a validação)
   - Duo__RequireVerifiedEmail=false (manter acesso das contas piloto durante a validação)
5. Validar entrega real, recuperação e persistência de token após reinício. Para testar o modo obrigatório sem afetar o piloto, use ambiente separado, banco isolado, chave JWT e remetente de teste. Só depois ativar Duo__RequireVerifiedEmail=true e Duo__AllowRegistration=true. Contas antigas sem e-mail confirmado precisarão confirmar ou recuperar a senha. Contas fictícias sem caixa postal não conseguirão entrar; não marque e-mails como verificados manualmente sem prova.
6. Deploy da main é automático no Railway; merge somente após build/teste local. JWTs emitidos antes desta versão não têm claim de versão e deixam de ser válidos; usuários entrarão novamente.
7. Conferir /ready, /api/auth/options, login e cadastro no HTTPS real, e testes de isolamento financeiro com três contas. Nenhuma migração nova prevista.

## Testes necessários
- dotnet build; dotnet test; npm run build. Testes unitários adicionados; ainda não executados.
- Desenvolvimento sem configuração de mail: login antigo, cadastro local com 12 caracteres, perfil e troca de senha. Produção com configuração incompleta: cadastro bloqueado, piloto continua funcionando quando RequireVerifiedEmail=false.
- Envio real: cadastro com endereço novo, login correto antes da confirmação recebe 403 quando obrigatória, confirmação exige senha e token, e-mail confirmado entra; reenvio, token inválido/expirado, repetição e troca de finalidade (reset não pode confirmar usando endpoint de confirmação). Verificar link após redeploy.
- Recuperação: endereço existente e inexistente recebem resposta genérica; link válido troca senha e confirma posse de email; senha anterior e JWT antigo falham; token reaproveitado falha. Testar conta não confirmada e concorrência. Senha errada não confirma email. Verificar lockout e limites. Confirmar que tokens e segredos não aparecem em logs, URLs do servidor ou mensagens públicas.
- Perfil e troca de senha exigem autorização, senha atual, nova senha válida; testar duas sessões. Alteração do perfil não altera finanças nem e-mail. Login/logout não persistem token no navegador.
- Testes de regressão: carteiras, extrato, empréstimos, confirmação/devolução/perdão, encerramento de casal e separação de dados antigos; validar versão de sessão no backend.
- Antes de liberar ao público: backup restaurável, política de privacidade/termos e canal de suporte/exercício de direitos LGPD; revisão de segurança independente, proteção contra abuso automatizado, limites por conta/IP confiável no proxy, monitoração e alertas, avaliar proteção do key ring em repouso e recuperação. Os limites atuais são locais ao processo, não distribuídos; latência pode permitir inferências sobre existência de conta apesar da resposta genérica. Não há MFA, revogação de sessão individual no servidor por logout, exclusão/exportação de conta, confirmação de mudança de e-mail ou auditoria de segurança completa. Operações em voo podem terminar durante revogação de JWT.
- Módulos restantes (cartões/faturas, recorrências, metas, orçamento, carteiras compartilhadas, relatórios e notificações) não fazem parte deste PR.
