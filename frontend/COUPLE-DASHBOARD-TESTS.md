# Dashboard do casal — validação local

Endpoint autenticado: GET /api/couples/dashboard?month=2026-12

Retorna o mês, o horário da consulta e os resumos own e partner. Cada resumo contém name, balance, income e expenses. Saldo é atual; receitas e despesas são do mês escolhido no fuso de Brasília.

## Testes manuais pendentes

Use duas contas fictícias já vinculadas e uma terceira conta não vinculada. Inicie o backend na porta 7043 e o frontend na porta 4200 com o proxy existente.

- [ ] Com todas as permissões desabilitadas no parceiro, a aba Casal apresenta três valores "Privado". A resposta HTTP contém null nos campos privados.
- [ ] Autorizar somente saldo no primeiro usuário; atualizar pela segunda conta e verificar que apenas balance possui valor numérico.
- [ ] Autorizar receitas e despesas separadamente; atualizar pela outra conta e conferir cada total contra o dashboard individual.
- [ ] Uma conta sem receitas/despesas autorizadas com valor real zero mostra R$ 0,00, não "Privado".
- [ ] Desativar uma permissão; atualizar pela outra conta e verificar que o valor passa a null.
- [ ] Sem token, o endpoint retorna 401; conta sem vínculo válido retorna 404; mês inválido retorna 400.
- [ ] Nenhuma resposta contém detalhes das carteiras, categorias ou movimentações do parceiro.
- [ ] Sair da aba, fazer logout e trocar de conta: os dados compartilhados anteriores são descartados.
- [ ] O resumo exibido é ocultado aproximadamente após 60 segundos; atualizar consulta permissões novamente.
- [ ] Interromper a API e atualizar a aba Casal: não exibir o resumo anterior.
- [ ] Compilar backend e frontend; executar testes .NET existentes.

## Limitações

Permissões são verificadas em um snapshot do banco a cada consulta. Revogação vale para novas consultas; não apaga informação anteriormente visualizada ou copiada. A interface oculta o resumo após um temporizador local (navegadores em segundo plano podem atrasá-lo). Não há atualização em tempo real. Não são calculados totais combinados ou diferenças que possam revelar métricas privadas. Não foram criadas migrations.
