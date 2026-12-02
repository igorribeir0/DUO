# Gate de lançamento DUO

## Estado confirmado
- Produção online com domínio e HTTPS, cadastro piloto restrito.
- Cadastro, confirmação, login e recuperação validados pelo proprietário.
- PR #21 e #22 na main.
- Retrospectiva financeira do PR #17 integrada nesta branch para validação.
- Nenhuma migration aplicada em produção nesta etapa.

## Bloqueadores
- Railway recusou backup manual tanto do PostgreSQL quanto do volume da aplicação
  porque o workspace não é Pro. Não houve upgrade.
- Antes de abrir o cadastro público, criar backup externo protegido e testar
  restauração isolada de banco e chaves de proteção de dados.
- Consolidar PRs #14 (cartões), #15 (personalização), #19 (metas) e #20 (contas),
  reconciliando modelos EF, exportação, dashboard, shell e migrations.
- PR #16 é administração exclusivamente local, não administração pública.
- Validar titular do serviço, canal de suporte real, política de privacidade,
  termos de uso, exclusão de conta e resposta a incidentes.
- Revisar as condições de segurança e privacidade com profissional qualificado.
- Executar build, testes e regressões em banco isolado; revisar scripts SQL.
- Não habilitar cadastro público antes da validação e autorização de lançamento.

## Backup externo PostgreSQL

Use pg_dump e pg_restore de versão compatível com o servidor. Obtenha a
conexão pública no painel Railway do PostgreSQL; não publique a credencial,
não coloque senha em argumento ou histórico de terminal. Use prompt de senha
ou arquivo pgpass protegido. Utilize TLS e confirme host, banco e usuário.
Em máquina confiável:

    pg_dump --host HOST --port PORT --username USUARIO --dbname BANCO --format=custom --no-owner --no-privileges --file duo-pre-lancamento.dump --password
    pg_restore --list duo-pre-lancamento.dump

Em banco separado e vazio (nunca no banco de produção):

    pg_restore --exit-on-error --no-owner --no-privileges --host HOST_TESTE --port PORT_TESTE --username USUARIO_TESTE --dbname BANCO_TESTE --password duo-pre-lancamento.dump

Configure PGSSLMODE=require ou verificação de certificado conforme a configuração
do endpoint. Verifique saída e código de retorno dos comandos. O dump contém
dados pessoais e financeiros: criptografe em repouso, limite acesso e armazene
fora do volume de produção. Não comite o dump nem envie pelo chat.
Confirme contagens de registros e testes de leitura/login no ambiente restaurado,
com envio de e-mail e integrações externas desabilitados.

O dump não inclui arquivos do volume /data. Faça cópia protegida das chaves em
/data/keys por um canal autenticado de operação e teste recuperação das chaves
em ambiente isolado, sem expor tokens ou material criptográfico. O volume
persistente não substitui backup. Não use endpoint HTTP público para exportar
chaves. Não há backup confirmado até testar a restauração de ambos.

## Sequência
1. Validar backup/restauração.
2. Consolidar funcionalidades e resolver migrations em branch de release.
3. Testar infraestrutura, isolamento, limites, operações financeiras e autenticação.
4. Publicar termos e privacidade revisados.
5. Pilotar release com cadastros restritos.
6. Ativar Duo__AllowRegistration=true somente com verificação obrigatória e
   e-mail funcional. Monitorar e fechar inscrições novamente em caso de falha.
