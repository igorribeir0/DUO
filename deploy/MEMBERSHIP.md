# Modelo comercial DUO

## Decisão
Não existe plano Free permanente. O piloto atual não representa um plano.
DUO Individual: um acesso completo aos recursos disponíveis.
DUO Casal: duas contas independentes, com um preço total mensal inferior
a duas assinaturas individuais. O desconto não depende de compartilhar senhas.
Uma única contratação para dois acessos é a proposta inicial; titular e
segundo beneficiário deverão aceitar o vínculo de cobrança separadamente
do compartilhamento de dados financeiros.

## Configuração de preços
Duo__Billing__IndividualMonthlyCents e Duo__Billing__CoupleMonthlyCents.
São valores inteiros em centavos, sem preço padrão fictício.
O valor total Casal precisa ser maior que Individual e menor que duas
assinaturas Individual. A economia exibida é calculada no servidor.
O checkout está explicitamente indisponível. Não há cobrança real.

## Cortesias
A tabela CourtesyPasses registra beneficiário, administrador, motivo,
início, fim opcional e revogação. Uma cortesia por conta, sem vínculo
automático com o parceiro. O passe sem vencimento exige confirmação
explícita. Conceder o passe aos dois integrantes, se necessário.
A operação é auditada e protegida pela política OwnerAdmin existente,
senha, TOTP, sessão curta e validação de alvo. Somente ambiente local
Development/loopback, com Duo:Admin:AllowCourtesyPasses=true e
admin configurado. Usar banco de teste isolado. Não expor esse painel em produção.
Conceder somente a contas ativas com e-mail confirmado.

## Limites desta implementação
A API de membership mostra a cortesia vigente, mas ainda não impõe paywall.
O acesso do piloto continua igual. O registro de cortesia não constitui
assinatura de pagamento nem modifica cobranças. A liberação efetiva de
recursos após pagamento e a expiração do acesso serão implementadas
junto com a autorização de assinatura no servidor.
Próximo passo: provedor, checkout, webhook autenticado/idempotente,
estado de assinatura e duas vagas, convite e aceite, cancelamento e
inadimplência, direito de acesso verificado no servidor (pagamento OU
cortesia ativa), mantendo login, recuperação e exportação disponíveis
mesmo sem assinatura. Separação de cobrança e dados pessoais, sem
repassar automaticamente a vaga para novo parceiro após desvincular.
Admin online exige fronteira independente e revisada; não habilitar
Development no Railway. Nenhuma migration ou mudança de produção feita.

## Testes
Validar preços ausentes, desconto real, valores em centavos, expiração
no instante limite, concessão e revogação, passe sem vencimento,
concorrência, motivo e alvo obrigatório, rejeição de usuário comum,
visibilidade só do próprio passe. Validar fluxo em banco isolado.
A CI deve gerar e validar a migration consolidada; revisar e versionar
os arquivos EF antes de qualquer aplicação em produção.
