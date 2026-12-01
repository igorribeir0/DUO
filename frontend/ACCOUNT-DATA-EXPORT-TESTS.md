# Exportação individual — dados e privacidade

## Uso
Minha conta > Meus dados e privacidade > confirme a senha atual > Baixar meus dados (JSON).
POST /api/account/export exige JWT válido e senha atual. Respostas sem cache; o arquivo é entregue somente à sessão autenticada. O formato versionado usa referências por ID, valores decimais e datas UTC, com tipos/status numéricos dos enums do domínio.

Inclui perfil próprio, carteiras próprias inclusive arquivadas, categorias próprias e categorias globais utilizadas, transações próprias inclusive estornadas, histórico da própria associação a casais e suas preferências, empréstimos acessíveis via LoanAccess (vínculo atual ou encerrado), itens e eventos correspondentes.
Não inclui senhas, hashes, stamps, tokens JWT, códigos de convite, credenciais externas, saldos compartilhados do parceiro, e-mail ou perfil do parceiro, nem outras carteiras ou transações. Registros de empréstimos incluem descrições digitadas pelos participantes; esses dados podem mencionar terceiros. Não compartilhe o arquivo. Não é um backup restaurável do banco, nem um procedimento de exclusão.

Limites por exportação: 1000 carteiras, 5000 categorias, 20000 transações, 1000 associações, 1000 empréstimos, 10000 itens, 20000 eventos. Acima de qualquer limite, retorna 409, sem truncamento. Ainda é necessário instituir um canal de suporte para exportações assistidas. A consulta usa snapshot RepeatableRead; não modifica os dados financeiros. As verificações da senha atual podem atualizar o contador de tentativas do Identity.

## Validação (contas fictícias, banco de teste)
1. PR #11 deve ser revisado e mesclado antes desta alteração. Este PR inicialmente tem a branch do #11 como base, para revisar apenas as mudanças adicionais. Após merge do #11, mudar a base para main antes de mesclar.
2. dotnet build, dotnet test, npm run build. Não foram executados nesta entrega.
3. Conta A cria carteira, categoria, receita, despesa, transferência e ajuste; arquiva carteira vazia; estorna uma movimentação. Exportar e conferir cada dado e o formato.
4. A/B têm empréstimos e um vínculo anterior. A encerra vínculo e cria um com C. Exportar A, B e C separadamente. C não pode exportar empréstimos de A/B; B não recebe dados do vínculo A/C; ninguém recebe carteira individual ou saldo privado do outro.
5. Exportar com senha errada, JWT ausente, JWT anterior à alteração da senha ou usuário desativado: deve falhar. Após troca de senha, usar nova autenticação.
6. Conferir que o JSON não contém PasswordHash, SecurityStamp, ConcurrencyStamp, tokens de convites, JWT, senha, segredos ou e-mails de outros participantes em campos de identidade. Verificar que nenhuma propriedade de navegação foi serializada.
7. Testar conta sem movimentações; múltiplas categorias; histórico além de cada limite (retorno 409 em vez de arquivo parcial); expiração durante a exportação; falha de rede; download no Chrome e Safari/iPhone.
8. Verificar que a exportação não altera saldos, vínculos ou dívidas. A operação não tem cache de dados no service worker.
9. Antes de liberar cadastro público, completar canal de suporte, aviso de privacidade e termos revisados, procedimento de solicitações de exclusão/anonymização que trate dívidas compartilhadas, backup/restore do banco, testes de e-mail e segurança. Este módulo isoladamente não comprova conformidade com LGPD.

Não há migration nova, deploy ou alteração no Railway.
