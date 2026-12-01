# Operações financeiras — roteiro de validação

## Escopo

PUT /api/transactions/{id}: edita receita/despesa privada confirmada, com ExpectedUpdatedAt obtido no extrato.
DELETE /api/transactions/{id}?expectedUpdatedAt=...: desconfirma lançamento privado; omita o parâmetro quando UpdatedAt for null.
POST /api/transactions/transfers: registra duas pernas atômicas, TransferOut (8) e TransferIn (9), ligadas pelo RequestId.
DELETE /api/transactions/transfers/{groupId}: cancela as duas pernas juntas.

Não há alteração de estrutura do banco. Os tipos 8 e 9 usam a coluna inteira já existente. Empréstimos e lançamentos compartilhados não são editáveis por estes endpoints.

## Testes manuais (pendentes)

- [ ] Editar valor, descrição, categoria, tipo, carteira e data de uma despesa fictícia; conferir saldo, extrato e resumo.
- [ ] Editar novamente o mesmo lançamento já alterado; testar exclusão dele com UpdatedAt atualizado.
- [ ] Excluir receita/despesa; conferir que sai do extrato, dashboard e resumo compartilhado autorizado, sem apagar a linha no banco.
- [ ] Com duas carteiras próprias, transferir R$ 100: origem diminui R$ 100, destino aumenta R$ 100, saldo total e receitas/despesas mensais não mudam.
- [ ] Extrato mostra duas pernas, com sinais opostos e mesmo TransferGroupId.
- [ ] Cancelar por qualquer perna; conferir que ambas desaparecem do extrato e os saldos voltam ao estado anterior.
- [ ] Bloquear transferência para a mesma carteira, carteira de outro usuário, valor zero/negativo ou mais de duas casas decimais.
- [ ] Repetir o mesmo RequestId sequencialmente e em paralelo: somente um par deve ser criado; verificar também após cancelamento.
- [ ] Simular edição/exclusão concorrente com versão antiga: HTTP 409 ou 404 caso já excluído, sem sobrescrever alterações recentes.
- [ ] Tentar editar/excluir movimentação de outra conta ou editar uma perna de transferência diretamente: negar.
- [ ] Testar perda de conexão e conferência do extrato antes de repetir uma operação.
- [ ] Executar dotnet build, dotnet test e npx ng build; testar a interface em desktop e Safari mobile.

## Limitações

Saldo negativo é permitido para representar a realidade financeira. Transferências são entre carteiras próprias de mesma moeda; não movimentam dinheiro no banco real. A exclusão é lógica (IsConfirmed=false); não existe ainda tela de restauração ou histórico completo de versões anteriores de edição. Transferências não são editadas diretamente: cancelar e criar outra. RequestId é mantido durante tentativas na mesma sessão, mas não persiste após logout/reload. O bloqueio de duplicação utiliza isolamento Serializable e exige testes reais no PostgreSQL. Não há idempotência geral para criação de receitas/despesas. Compilação e testes de integração ainda pendentes.
