# Metas financeiras — validação local

Branch feature/financial-goals. Nova persistência: FinancialGoals e GoalContributions.
Não aplicar esta branch em produção antes de gerar, revisar e testar as migrations.
Integração com PR #14 (cartões), #15 (fotos), #16 (admin), #17 (insights) exige
reconciliar DbContext, Program.cs, exportação, shell e snapshot de migrations.

## Regras de negócio
- Uma meta pessoal só é acessível pelo criador. Meta compartilhada tem dois participantes fixos, definidos pelo casal ativo na criação. Criador deve confirmar que título e contribuições ficarão visíveis aos dois, mesmo após desvincular.
- Ambos podem registrar e retirar seus próprios valores enquanto vinculados e meta ativa. Não podem retirar valores do outro. Contribuições não ultrapassam a meta; retirada não torna o saldo próprio negativo. Só o criador pode arquivar ou reativar, enquanto houver vínculo.
- Após desvincular, histórico compartilhado é somente leitura para os dois antigos participantes; um novo parceiro não tem acesso a metas anteriores. Não são incluídos saldos de carteiras de terceiros.
- Registros são anotações de planejamento, não transferência bancária, receita, despesa ou reserva real. Valores em BRL, centavos. Histórico preservado. Meta e prazo não editáveis nesta primeira versão; arquivar preserva dados.
- Limites: 200 metas criadas por conta, 500 eventos por meta, 20 metas por página. Exportação inclui metas autorizadas e seus eventos. Idempotência por identificador de requisição, transações serializáveis e token de concorrência em metas.

## Teste
1. No backend: dotnet build; dotnet test. No frontend: npm run build. Assistente não executou esses comandos.
2. Configurar explicitamente PostgreSQL de teste e verificar conexão (não usar banco de produção).
3. Gerar e inspecionar migration/snapshot:
   dotnet ef migrations add FinancialGoalsV1 --project Duo.Infrastructure --startup-project Duo.Api
   dotnet ef migrations script --project Duo.Infrastructure --startup-project Duo.Api
   Aplicar apenas em banco de teste após revisar Up e Down:
   dotnet ef database update --project Duo.Infrastructure --startup-project Duo.Api
4. Em Início > Minhas metas e nossos sonhos, criar meta pessoal de R$ 1000, aportar R$ 100, retirar R$ 20, conferir progresso 8%, histórico e saldos financeiros inalterados.
5. Criar meta compartilhada entre duas contas fictícias vinculadas. Cada participante contribui e consulta histórico. Terceira conta deve receber 404 no histórico/escrita e não listar meta. Testar trocar GUID diretamente, usar casal de outra pessoa, token ausente, valor inválido, mais que meta, retirada superior à contribuição própria, requisição repetida e concorrência. Testar arquivo exportado.
6. Desvincular casal: ambos mantêm somente leitura, não podem contribuir, retirar nem arquivar; vincular novo parceiro e verificar ausência de acesso ao histórico antigo. Conferir que o antigo participante não vê metas pessoais nem novas do parceiro.
7. Arquivar/reativar pelo criador, testar atualização concorrente e paginação. Validar ocultação visual e logout. Em erro incerto, atualizar e conferir histórico antes de repetir; não presumir que uma requisição falhou.
8. Integrar em sequência após testes, com uma migration final revisada e backup/restore verificados. Main dispara deploy; não mesclar prematuramente.

Pendências para evolução: edição auditada de meta, transferências reais opcionais com vinculação a carteiras, lembretes, permissões de compartilhamento adicionais, acessibilidade e testes de integração automatizados.
