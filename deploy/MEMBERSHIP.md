# DUO — assinaturas e lançamento comercial

Não existe plano Free. Individual tem uma conta, Casal tem duas contas
independentes com desconto; passe de cortesia é individual, revogável e pode
ser concedido sem vencimento. O vínculo de cobrança não ativa compartilhamento
financeiro. Uma vaga não pode ser aceita por quem tem outra contratação aberta.

## Configuração Stripe (ainda desativada)

A integração usa Checkout hospedado, API 2024-06-20, cartões recorrentes BRL,
preços mensais fixos (uma unidade), sem avaliação, cupom, prorrata ou imposto
automático nesta primeira integração. Confirmar obrigações fiscais antes de
vender; se houver alteração no total, a conciliação não libera acesso.
O provedor deve suportar cancelamento no portal; não habilitar mudança de preço
ou plano pelo portal nesta versão. Não compartilhar segredos no chat ou Git.

1. Criar/ativar conta comercial no Stripe e concluir verificação do titular.
2. No ambiente de teste, criar dois produtos/preços BRL recorrentes mensais.
   Preço Casal > Individual e < duas vezes Individual. Sem trial.
3. Configurar portal de clientes com cancelamento no fim do período e atualização
   do meio de pagamento. Desabilitar atualização de plano no portal.
4. Configurar webhook de eventos snapshot, endpoint /api/membership/stripe/webhook,
   versão 2024-06-20, eventos:
   - checkout.session.completed e checkout.session.expired
   - customer.subscription.created, updated, deleted
   - invoice.paid, invoice.payment_failed
   - charge.refunded, charge.dispute.created, charge.dispute.closed
5. Configurar variáveis num ambiente isolado (banco e segredos exclusivos):

    Stripe__SecretKey = chave restrita de teste com acesso necessário
    Stripe__WebhookSecret = segredo de assinatura do endpoint
    Stripe__IndividualPriceId = price_...
    Stripe__CouplePriceId = price_...
    Duo__Billing__IndividualMonthlyCents = valor aprovado em centavos
    Duo__Billing__CoupleMonthlyCents = valor total aprovado em centavos
    Duo__Billing__Enabled = true
    Duo__Billing__LiveMode = false
    Duo__Billing__AllowLivePayments = false
    Duo__Billing__RequireSubscription = false

    Test payments only unlock Development; never change the actual Railway
    production environment to Development. Test on an isolated local or CI
    environment or a separately reviewed non-public sandbox.

6. Testar fluxo completo com cartão de teste, confirmação pelo webhook,
   sincronização por API, renovação, falha, expiração, cancelamento, reembolso,
   disputa, repetição e ordem invertida de eventos, retorno após fechar navegador,
   dois checkouts concorrentes, falha de rede depois de criar sessão, preço
   incorreto, uso de modo teste contra produção, convite, aceite, revogação e
   expiração da vaga. Simular 402, cortesia e exportação sem assinatura.
7. Antes de aceitar clientes, revisar e versionar migration/snapshot gerados
   na CI, validar restauração, termos, privacidade, suporte e admin de produção.
   Aprovar titular, preço, política de cobrança/cancelamento e obrigações fiscais.
   Criar preços e webhook live separados, publicar segredos diretamente no
   Railway. Ativar LiveMode e AllowLivePayments somente após teste e aprovação.
   Ativar RequireSubscription=true e registro público somente após conferir
   concessão de cortesias/assinaturas para as contas existentes.

## Estado da autorização

Com RequireSubscription=false o piloto permanece acessível; não existe um
plano gratuito comercial. Com true, novos lançamentos e outras mutações
financeiras exigem assinatura paga vigente ou passe ativo, verificados no
servidor. Histórico é somente leitura; login, recuperação, exportação,
exclusão de fotos, encerramento do vínculo financeiro e controles de
privacidade permanecem disponíveis. A leitura de dados históricos não é uma
assinatura gratuita. Revogação da cortesia não cancela cobrança existente.

O acesso pago exige identidade, modo live em produção, preço BRL esperado,
uma unidade, última fatura paga, charge bem-sucedida sem estorno/disputa
e período vigente. A sincronização confere a API do provedor após verificar
assinatura HMAC do webhook. Eventos repetidos não estendem acesso; estado
atual é relido. O cache local expira em cinco minutos. Pedidos de checkout
são persistidos antes de chamar o provedor com idempotency key; se houver
resultado desconhecido e expiração, bloquear nova contratação até conciliar
com o suporte para evitar duplicar cobrança. Convites de vaga expiram em
24 horas e só seu hash é persistido. Não incluir tokens e dados de cartão
na exportação de conta ou nos logs.

Limites: sem troca de plano automática/prorrata, descontos adicionais,
Pix recorrente, assinatura por boleto, cadastro de cartão local ou
cobrança simulada. A integração ainda exige testes reais no sandbox Stripe;
a CI não prova liquidação/renovação ou comportamento de webhooks reais.
Admin de cortesia permanece exclusivamente local protegido por senha, TOTP
e sessão de cinco minutos, com Duo:Admin:AllowCourtesyPasses=true.
Não expor Admin por Development no Railway. Para operação comercial online,
proteger o painel com fronteira separada, autenticação forte e auditoria
persistente. Nenhuma cobrança foi criada nesta mudança.
