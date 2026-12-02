# DUO Insights — testes locais

Branch feature/financial-insights, partindo da main com PR #13. Sem migration, sem nova dependência. Não inclui PRs #14 (cartões), #15 (fotos) e #16 (admin local), que aguardam validação. Após testar, integrar revisando conflitos no shell e Program.cs; quando integrar #14, incluir CardBillPayment nas despesas e atualizar categoria "Faturas de cartão", em consistência com Dashboard.

## Regras
- GET /api/insights?month=yyyy-MM, JWT obrigatório, usuário ativo, rate limit, sem cache, snapshot consistente, consultas EF parametrizadas e restritas ao próprio usuário/carteira. Nunca consulta dados financeiros do parceiro.
- Até 6 meses consecutivos terminando no selecionado; mês corrente parcial, calendário de São Paulo; não aceita meses futuros; limite inferior janeiro/1900.
- Receitas e despesas confirmadas (inclui carteiras arquivadas), sem transferências, empréstimos, ajustes ou estornos. Resultado = receitas - despesas, não saldo bancário nem dinheiro efetivamente reservado. Taxa de resultado nula quando receita = 0. Comparação só entre meses concluídos com registros.
- Cinco maiores categorias do mês, percentual sobre o total das despesas registradas. Categoria não autorizada não revela nome.
- Conquistas calculadas no período, não prêmios persistidos: algum registro; três meses com registros; mês concluído positivo; mês concluído com resultado >= R$ 1.000. Não exigem gastos; não geram dinheiro ou alteram contas. Alterar lançamentos recalcula tudo.
- Ocultar valores oculta gráficos, categorias e conquistas da tela; não é controle de acesso. A API continua restrita por JWT. Nenhuma gravação ou nova tabela.

## Verificação
1. dotnet build e dotnet test (backend); npm run build (frontend). Iniciar ambos normalmente. Assistente não executou build/test.
2. Em Início > Minha evolução, acessar mês atual e anteriores, atravessar janeiro/dezembro. Verificar datas, meses vazios, conta recém-criada, mensagens de erro e retry.
3. Com dados fictícios no mesmo mês concluído: receita 3000, despesas 1000/500 (categorias distintas), transferência 200, empréstimo 300 e ajuste 100. Esperado receita 3000, despesa 1500, resultado 1500, taxa 50%, categoria 66,67% e 33,33%. Transferência/empréstimo/ajuste não entram. Estornar ou editar despesa e atualizar para confirmar recomputação. Usar somente banco de teste.
4. Mês com receita zero e despesa positiva: taxa nula, resultado negativo; sem conquista falsa. Atual parcial não conquista marco de mês concluído. Três meses com lançamentos ganha consistência. Não chamar ausência de registros de economia.
5. Login A e B em sessões distintas, vincular casal, alterar permissões; A não recebe dados de B em /api/insights. Token inválido ou ausente deve retornar 401. Mês futuro/entrada inválida 400. Testar expiração/logout, troca de aba, valores ocultos e mobile.
6. Comparar totais com o dashboard e extrato na mesma competência. Testar acessibilidade e layout sem overflow. Nenhum dado novo em exportação porque insights são derivados de registros já exportados.
7. Não mesclar automaticamente em main antes dos testes. Main aciona deploy Railway. Nenhuma alteração em produção foi feita.
