# Carteiras e empréstimos — validação do primeiro incremento

## Entregue
Edição de nome, tipo e cor sem alterar saldo inicial; arquivar carteira zerada e reativar; extrato filtrado no servidor por carteira; identificação por siglas bancárias (não logotipos oficiais). Carteiras arquivadas continuam no histórico e no saldo total para não esconder valores caso haja correção histórica. Novos lançamentos escolhem carteiras ativas. 
Em empréstimos confirmados, cada pessoa pode registrar explicitamente a saída/entrada real por item e por devolução. O servidor calcula o valor a partir do item/evento, vincula LoanId e usa uma chave primária determinística por usuário e origem para impedir repetição concorrente. Não há postagem automática na carteira alheia, nem movimento de perdão. Receita/despesa mensal mantém a regra anterior, excluindo tipos de empréstimo. Data do caixa segue a data original do item/evento; não há alteração retroativa automática.

## Testar antes de merge
- dotnet build; dotnet test; npm run build.
- Criar carteira, editar nome/tipo/cor; saldo inicial e saldo permanecem iguais.
- Arquivar carteira zerada, confirmar que sai dos seletores ativos, consultar histórico, reativar; bloquear arquivamento não zerado.
- Editar/excluir lançamento histórico de carteira arquivada ou cancelar transferência antiga: saldo total continua incluindo eventual saldo residual arquivado.
- Filtrar extrato por carteira e mês; testar paginação e tentativa de acessar carteira de terceiro.
- Confirmar empréstimo fictício de R$ 100, registrar saída do credor e, apenas se houve transferência real, entrada do devedor. Verificar saldo de cada carteira.
- Registrar devolução de R$ 30, registrar recebimento/pagamento individual, perdoar R$ 20: perdão não altera caixa.
- Repetir mesma postagem via API sequencialmente e em paralelo: somente uma movimentação por usuário e origem.
- Bloquear posting de empréstimo não confirmado, perdão, carteira alheia, usuário não membro e item/evento alheio.
- Testar valores já lançados manualmente: não repetir. Verificar falhas de rede e atualização.
- Testar iPhone e desktop.

## Limitações e próximos incrementos
Não há migração nesta entrega. O vínculo de empréstimo exige escolha e confirmação explícitas de cada usuário, não é automático na criação/devolução. Não há edição/cancelamento do lançamento integrado nesta versão; usar somente dados fictícios até implementar correção segura. Valores previamente lançados como despesas/receitas não podem ser detectados automaticamente. Siglas não são logotipos oficiais. Arquivamento concorrente e integridade dos saldos precisam de testes reais no PostgreSQL; edição concorrente usa versão/isolamento. Não houve build ou testes de integração nesta entrega.
Próximos módulos: cartões de crédito e faturas (compras por competência; pagamento liquida passivo sem duplicar despesa); carteiras compartilhadas (ACL, contribuições e gastos atômicos, regras de titularidade e revogação, sem duplicar saldos individuais); metas/reservas (separar alocação virtual de transferências reais); marcas oficiais somente com fonte e licença apropriadas. Não publicar até validar.
