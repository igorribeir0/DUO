# Contas e vencimentos — validação

Branch feature/bills-calendar, baseada na main (PR #13).
Nova tabela ScheduledBills, coluna Transactions.ScheduledBillId, FK e índice único
filtrado para uma baixa confirmada por conta. Migration/snapshot ainda não gerados.
O código não foi compilado nem executado pelo assistente.

## Regras
- Somente contas individuais. Receitas/despesas avulsas ou série finita mensal de
  2 a 24 vencimentos, cada um com o mesmo valor. Sem execução automática de pagamentos.
  No fim de mês, usa o último dia válido sem deslocar o dia original da série.
- Vencimento é data de planejamento, não altera saldo. Baixa integral confirma
  movimentação normal de receita/despesa na carteira própria ativa em BRL na data
  efetiva (até hoje, fuso de São Paulo). Valores seguem o regime de caixa.
- Uma baixa ativa por conta, transação serializável, controle de versão. Estorno
  marca a movimentação como não confirmada e reabre a conta; histórico fica na exportação.
  É preciso reativar carteira arquivada para estornar. Cancelamento individual
  exige conta não baixada; outros vencimentos da série permanecem.
- Calendário em formato agenda por data, resumo pendente do mês e totais de vencidas
  de todos os meses. Categoria inativa na baixa é omitida.
- Limite de 2400 vencimentos por conta de usuário. Identificador de série evita
  criação duplicada. Limites de requisição e consultas restritas ao usuário.
- Sem baixa parcial, edição de valor/data, cancelamento em lote, recorrência
  ilimitada, notificações ou integração bancária nesta versão.

## Testes locais
1. Verificar banco PostgreSQL isolado (não usar Railway de produção).
2. dotnet build; dotnet test; npm run build.
3. Gerar migration e inspecionar Up/Down e snapshot:
   dotnet ef migrations add ScheduledBillsV1 --project Duo.Infrastructure --startup-project Duo.Api
   dotnet ef migrations script --project Duo.Infrastructure --startup-project Duo.Api
   Somente em banco de teste:
   dotnet ef database update --project Duo.Infrastructure --startup-project Duo.Api
4. Início > Contas e vencimentos. Criar despesa R$ 120 e receita R$ 300.
   Conferir pendências e saldo inicial inalterado. Confirmar ambas na carteira.
   Saldo varia +180; dashboard, extrato e Insights (após integração) reconhecem
   os lançamentos. Estornar a despesa; saldo varia +120 e conta reabre.
5. Criar série de 3 meses iniciando em 31/01; datas 31/01, 28 ou 29/02, 31/03.
   Navegar meses, filtrar status, cancelar apenas uma ocorrência, conferir totais.
6. Testar data futura de baixa, categoria/carteira de outro usuário, GUID de conta
   alheia, JWT ausente, valor inválido, concorrência, duplo clique, versão antiga e
   requisição repetida. Deve haver exatamente uma movimentação confirmada por conta.
7. Testar exportação incluindo baixas estornadas e vínculos. Não permitir
   alteração/estorno genérico de lançamentos de conta fora da API de contas;
   conferir todas as rotas de edição após integrar demais PRs.
8. Testar celular, logout, erro de rede, recuperação após atualizar e moeda.
   Confirmar a configuração do banco de teste antes de gerar/aplicar migrations.
9. Reconciliar shell, exportação, Program.cs e DbContext com PRs #14–#19.
   Consolidar migrations, validar backup e restauração antes de deploy.

Próximas evoluções: edição auditada, baixa parcial, gestão de séries, calendário
em grade, alertas de vencimento, central de notificações.
