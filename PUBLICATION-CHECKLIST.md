# Revisão antes de tornar o código público

O repositório original permanece privado. A revisão inicial de configurações da main e de branches selecionadas não certifica a ausência de segredos no histórico completo.

- Manter senhas do banco, chaves JWT, tokens de e-mail e dados de usuários fora do Git; usar variáveis de ambiente ou um gerenciador de segredos.
- Auditar todas as referências, commits antigos, arquivos binários, tags, releases, artefatos de CI, anexos, issues e PRs; verificar também informações pessoais e dados de teste. Não registrar valores de segredos no relatório.
- Revogar e substituir credenciais reais que tenham sido commitadas, mesmo que o arquivo tenha sido removido. Coordenar mudanças com os serviços ativos e verificar o funcionamento após a rotação.
- Para publicar apenas o projeto financeiro como portfólio, preferir um repositório separado com snapshot revisado, sem histórico, sem a branch da loja e sem configuração de produção. Testar a compilação com configurações locais e dados fictícios. Não incluir banco, volumes, arquivos de chaves, logs ou backups.
- Não mudar a visibilidade do repositório original antes de uma auditoria completa e da revisão de seu histórico e metadados. Não reescrever branches de produção sem backup e plano de migração.

Os bloqueios do .gitignore ajudam a evitar novos commits acidentais; não removem arquivos já rastreados ou versões históricas.
