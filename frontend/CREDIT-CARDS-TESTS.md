# Cartões — piloto 1

## Comportamento
Cadastro de até 20 cartões próprios em BRL, com apelido, limite total e dia de vencimento. Nunca inserir PAN/CVV/credenciais. Compras manuais, até 36 parcelas, primeiro mês de fatura escolhido de acordo com a fatura real. Parcelas distribuem todos os centavos; limite comprometido soma todas as parcelas ainda não pagas. Vencimento no último dia do mês quando necessário. Compra não mexe na carteira. Pagamento integral de fatura registra uma saída real na data atual, com TransactionType.CardBillPayment=12, e libera o limite. Despesas do dashboard são por caixa (faturas no mês pago, categoria Faturas de cartao), inclusive no compartilhamento autorizado. Não lançar a mesma compra como despesa comum. Não gera pagamento bancário. Não há cálculo de juros, fechamento automático, pagamento parcial, alteração de limite/dia, importação de faturas, cashback, reembolso de compras já pagas, ou categorização de cada parcela nesta versão. Cancelamento de compra permitido somente antes de qualquer parcela paga. Correção de lançamento errado de pagamento estorna a transação e reabre a fatura; não simula estorno bancário. Saldos negativos permitidos como no restante do DUO. Dados somente do dono, não compartilhados automaticamente. Exportação JSON v2 inclui cartões próprios.

## Migração obrigatória — não mesclar antes
Quatro novas tabelas no modelo EF. A migration e o snapshot NÃO foram gerados nesta entrega (ambiente do assistente sem SDK dotnet). Gerar localmente na branch feature/credit-cards:
```powershell
cd backend
dotnet build
dotnet test
dotnet ef migrations add CreditCardsV1 --project Duo.Infrastructure --startup-project Duo.Api
```
Revisar Up/Down e snapshot, confirmar que a migration não inclui alterações destrutivas ou alheias ao módulo. Commitar os arquivos gerados na branch e não aplicar no PostgreSQL do Railway sem backup verificável e validação. Usar banco de teste isolado por variável ConnectionStrings__DefaultConnection (sobrepõe user-secrets), e só nesse banco executar dotnet ef database update --project Duo.Infrastructure --startup-project Duo.Api. Não apontar para o banco compartilhado do piloto ao executar update. O /ready exige migrations aplicadas; planejar aplicação em produção antes do deploy, com backup e revisão. PR #13 precisa entrar na main antes; retargetar este PR para main antes do merge.

## Testes
- dotnet build, dotnet test, npm run build; testes adicionados, não executados pelo assistente.
- Limite 1000, compra 300 em 3 parcelas: comprometido 300, disponível 700, carteira inalterada. Faturas 100 em meses consecutivos.
- Compra de 100 em 3: 33,34 + 33,33 + 33,33; mês fevereiro com vencimento dia 31.
- Registrar pagamento 100 usando carteira própria; limite disponível 800, comprometido 200, saldo da carteira diminui 100, despesa mensal soma 100 uma única vez. Extrato não permite edição/exclusão comum do pagamento.
- Repetir mesma requisição e pagamento concorrente: apenas um registro. Fatura já paga impede compra que altere aquela fatura. Valor esperado alterado ou cartão alheio deve falhar. Limite insuficiente, parcelas inválidas, mês anterior à compra ou data futura devem falhar.
- Corrigir lançamento errado: pagamento estornado, carteira e limite retornam ao estado anterior, fatura reabre. Repetição da correção não duplica. Novo pagamento com novo RequestId funciona. Cancelar compra somente se nenhuma parcela paga. Histórico permanece.
- Testar com A/B e IDs adulterados: B não consulta nem altera cartão de A, não usa carteira alheia. Exportação inclui cartões próprios e nenhuma credencial.
- Testar falha de rede e recarregar antes de iniciar nova tentativa; IDs de requisição mantidos apenas na sessão, não sobrevivem reload/logout. Limites: 1000 compras/cartão, exportação limitada; listagem de compras ainda não paginada. 
- Confirmar que módulos existentes continuam funcionando, em desktop e iPhone.
- Não publicar para usuários reais antes dos testes, migration e backup, e demais etapas de segurança/privacidade.
