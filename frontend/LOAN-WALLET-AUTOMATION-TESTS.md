# Carteiras 3.0 — validação

## Fluxo implementado
- Criar empréstimo: escolher carteira de saída (inclusive carteira de dinheiro físico) ou somente dívida. Uma carteira de origem para todos os itens. Quando selecionada, o débito é registrado no mesmo commit do empréstimo, inclusive enquanto aguarda confirmação.
- Confirmar dívida: devedor pode escolher carteira de entrada, somente se recebeu todo o dinheiro nessa carteira, ou confirmar sem caixa. Para compras pagas diretamente pelo credor, não registrar entrada fictícia. Para meios mistos, registrar os itens individualmente depois.
- Registrar devolução: credor escolhe carteira de recebimento ou somente baixa de dívida. Devedor registra sua própria saída individualmente. Perdão não movimenta caixa.
- Estorno de lançamento vinculado: cancela a contabilização do registro original, com motivo e data na observação. A dívida permanece igual. Reativação na carteira correta usa a mesma identidade e versão. Não é transferência bancária, nem devolução efetiva, nem lançamento compensatório em outra data. Histórico limitado a 1000 caracteres por lançamento; não é trilha contábil imutável.
- Rejeição/cancelamento da dívida não devolve dinheiro automaticamente: o caixa registra fatos reais. Só estorne se a contabilização estiver errada.
- Ajuste de saldo: informe saldo real e motivo; diferença vira movimento específico de ajuste, sem alterar saldo inicial, receitas/despesas mensais. A versão e o saldo esperado são conferidos.
- Chave de criação de empréstimo protege repetição da mesma solicitação enquanto a tela mantém a chave; não detecta registros manuais antigos ou uma nova chave após logout/reload. O servidor preserva o comportamento de clientes antigos que não enviam a chave.
- Não há migrations novas previstas: propriedades novas são contratos e tipos de movimentação armazenados no inteiro existente, sem mudança de colunas.

## Testes antes do merge
Use duas contas de teste e valores fictícios, em ambiente Development.
1. dotnet build; dotnet test; npm run build.
2. Credor com saldo 1000, emprestar 200 com carteira selecionada: saldo 800 antes da confirmação; devedor não muda.
3. Confirmar com carteira receptora: +200 no devedor; credor continua 800. Repetição da confirmação não duplica.
4. Registrar devolução de 50 na carteira do credor: saldo 850; dívida 150. Registrar saída do devedor: -50. Perdoar 20: dívida 130; caixa inalterado.
5. Criar empréstimo sem carteira e confirmar sem carteira: nenhum saldo muda. Testar compra paga pelo credor sem entrada na conta do devedor.
6. Estornar uma postagem incorreta, verificar saldo e dívida; reativar na carteira correta; verificar que o saldo total não foi duplicado. Verificar motivo no histórico. Repetir com requisições concorrentes e versão antiga.
7. Rejeitar/cancelar empréstimo cuja saída já foi registrada: caixa não muda até correção explícita.
8. Ajustar saldo 850 para 835 com motivo: diferença -15, receitas/despesas inalteradas, motivo no extrato. Repetir ajuste com saldo esperado antigo: conflito.
9. Rejeitar carteira de outro usuário, carteira arquivada, item/evento de outro empréstimo, repetição de chave e versões antigas. Testar transações simultâneas com arquivamento e ajuste, reversão e nova postagem.
10. Testar saldo, extrato, dashboard do casal, login, transferências e telas mobile. Verificar que versões antigas de dados continuam funcionando.

## Situação
Testes unitários adicionados para identidade e direção do lançamento; compilação e execução ainda não verificadas. Testes reais no PostgreSQL são indispensáveis. Sem deploy nem alterações no banco. Usar apenas dados fictícios enquanto não validar. As listas de empréstimos/postagens seguem o limite existente de 100 empréstimos.

## Roadmap não implementado nesta branch
1. Cartões e faturas: passivo separado, compras à vista/parceladas, limite, fechamento e pagamentos sem duplicação.
2. Recorrências e vencimentos: agenda persistente, ocorrências idempotentes, baixa confirmada e previsão de saldo.
3. Carteiras compartilhadas: membros autorizados, contribuições e gastos atômicos, política de titularidade e revogação.
4. Metas e reservas: alocação separada de saldo real; individual e casal.
5. Orçamentos por categoria/mês e comparativos.
6. Relatórios históricos e exportação.
7. Notificações e preferências.
8. Perfil, troca e recuperação de senha e revisão de segurança.
9. Identidade bancária oficial com direitos de uso verificados.
10. Deploy e testes de segurança, backup e instalação em iOS.
