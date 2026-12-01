# Encerramento de vínculo — validação

## Regras
- Qualquer integrante pode encerrar unilateralmente o vínculo pelo ID específico do casal, após confirmação visual. Não é necessário consentimento do outro integrante.
- Em uma transação serializável, desativa o casal e suas duas associações, grava EndedAt/LeftAt, revoga compartilhamento e cancela convites pendentes. Não exclui usuários, carteiras, empréstimos ou movimentações, nem altera saldos.
- Ambos podem criar/aceitar novo convite; as novas permissões nascem desativadas. O vínculo anterior não é reativado.
- Dívidas anteriores continuam com os participantes originais, inclusive as pendentes; eles podem confirmar/rejeitar, registrar devolução/perdão conforme o papel e corrigir lançamentos próprios. O encerramento não cancela ou quita dívidas. Um parceiro novo não recebe registros de outro relacionamento.
- Novos empréstimos exigem ExpectedCoupleId, e PUT /api/couples/privacy exige CoupleId. Clientes antigos que não enviarem esses IDs precisam ser atualizados.
- Resumo compartilhado novo não é autorizado após o encerramento. Dados já exibidos na outra sessão podem permanecer até a atualização ou expiração do resumo (60 segundos); não há revogação em tempo real nem apagamento de informações que já foram vistas.
- Listagem carrega até 100 empréstimos do vínculo atual e 100 dos anteriores; a API de empréstimos possui paginação. A interface ainda não pagina históricos antigos.

## Testes com três contas fictícias A, B, C
1. dotnet build, dotnet test e npm run build.
2. A e B criam vínculo, autorizam compartilhamento, registram empréstimo pendente e outro aberto.
3. A encerra o vínculo. GET /api/couples/me retorna Single nas duas contas. GET /api/couples/dashboard?coupleId=<antigo> retorna 404 para ambas após encerramento. Saldos, receitas e despesas individuais permanecem iguais.
4. A ou B podem criar novo convite; A vincula C. Permissões novas estão desativadas, antigo convite não é reutilizável.
5. A e B veem os empréstimos antigos com indicação de vínculo anterior. A consegue registrar devolução, perdão e ajustes de caixa conforme regras anteriores. C não consegue consultar ou alterar essas dívidas por ID, nem listar os lançamentos de A ou B. Empréstimo novo de A é associado somente ao vínculo com C.
6. Repetir POST /api/couples/<antigo>/end depois do novo vínculo: não afeta o novo. C não consegue encerrar o vínculo antigo.
7. Tentar salvar privacidade com ID antigo, criar empréstimo com ExpectedCoupleId antigo, acessar resumo antigo ou cancelar convite com ID diferente: não altera novo relacionamento.
8. Encerrar por B, inclusive se A estiver indisponível, e testar simultaneamente criação de dívida/alteração de privacidade/encerramento. Em conflitos, atualizar a tela e conferir dados.
9. Confirmar que gerar novo convite continua exibindo o código correto. Testar cancelamento e aceitação de convite. Testar filtros Todos, Vínculo atual e Vínculos anteriores.
10. Revisar login, logout, troca de abas e erros de rede. Em caso de falha após confirmação do encerramento, atualizar antes de nova operação.

Nenhuma migration prevista: usa colunas existentes. Não houve alteração no banco, merge, deploy, compilação ou execução dos testes nesta entrega.
