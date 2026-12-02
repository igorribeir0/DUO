# Configuração de e-mail em produção

Em uma implantação própria, verifique o domínio no provedor de hospedagem e de e-mail. A API key de envio é configurada diretamente no Railway; não vai no Git, nos logs ou nas conversas.

## Ordem de publicação

1. Testar o build deste PR (`docker build -t duo-email-ready .`), o script de inicialização e o UID efetivo da aplicação. O runtime deve ser o usuário app após o bootstrap. Testar com PostgreSQL isolado.
2. Integrar este PR na main após aprovação e confirmar o deploy saudável do novo commit antes de configurar RAILWAY_RUN_UID=0. Não aplicar essa variável à imagem antiga.
3. Revisar as alterações pendentes do Railway. Volume privado de 500 MB montado em /data, sujeito ao plano e cobrança por armazenamento utilizado. Nunca montar em wwwroot. Manter DUO App com uma réplica.
4. Com a imagem nova confirmada, configurar:
   - DataProtection__KeyPath=/data/keys
   - RAILWAY_RUN_UID=0 (bootstrap somente; script executa dotnet como app)
   - Duo__PublicUrl=https://app.example.com
   - Duo__EmailEnabled=true
   - Email__From=DUO <conta@example.com>
   - Email__ApiKey (configure sua própria chave de teste em ambiente privado)
   - Duo__AllowRegistration=false
   - Duo__RequireVerifiedEmail=false inicialmente, para preservar acesso das contas existentes.
5. Publicar após confirmação. Validar /ready, /api/auth/options, logs sem segredos, permissões de /data/keys, persistência de arquivos e UID não-root do dotnet. O endpoint options informa prontidão configuracional, não prova entrega de e-mail.
6. Testar recuperação com uma conta de teste cujo e-mail o proprietário controla, inclusive uso do link após redeploy. Não ativar rastreamento de cliques/abertura para e-mails de autenticação.
7. Confirmar e-mails das contas existentes antes de exigir verificação global. Testar fluxo de cadastro com confirmação e recuperação em ambiente isolado. Fazer backup e testar restauração de dados e chaves, guardar chaves com proteção de acesso e criptografia no armazenamento de backup. Não abrir cadastro público antes desses testes.
8. Somente após validação e autorização, definir Duo__RequireVerifiedEmail=true e Duo__AllowRegistration=true, publicar e testar uma conta nova. Se houver falha, fechar novos cadastros (AllowRegistration=false) e investigar sem apagar contas.
9. PRs de funcionalidades ainda precisam de consolidação, testes e migrations revisadas. Não publicar o DUO Admin local como se fosse administrativo de produção.

Sem chave de e-mail ou persistência confirmada, não contornar a proteção de cadastro da API. Nenhum backup Railway foi confirmado. O novo volume não substitui backup.
