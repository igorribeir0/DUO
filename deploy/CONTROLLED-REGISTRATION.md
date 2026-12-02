# Cadastro piloto em produção

O cadastro público permanece desabilitado (Duo__AllowRegistration=false).
A aplicação exibe o formulário quando existe um endereço piloto válido,
o e-mail está configurado e Duo__RequireVerifiedEmail=true. No servidor,
somente o endereço configurado em Duo__RegistrationPilotEmail pode criar
uma conta enquanto o cadastro público estiver fechado. O endereço não
aparece no endpoint de opções. Nenhuma senha ou chave deve ser compartilhada.

Configure o endereço de teste que você controla diretamente nas variáveis
do DUO App. Teste a criação, o recebimento do link, confirmação com senha,
login e recuperação. Antes de ativar, saiba que a exigência global de
confirmação impede login de contas antigas não confirmadas; contas reais
podem usar recuperação de senha ou reenvio de confirmação. Contas de
teste fictícias não conseguirão confirmar um endereço que não controlam.

Valide outros endereços rejeitados, código de confirmação inválido,
duplo cadastro e persistência do token de recuperação após redeploy.
Para encerrar o piloto, remova Duo__RegistrationPilotEmail ou deixe
seu valor vazio, mantendo AllowRegistration=false e a verificação ligada.
Não desabilite a verificação para contornar falhas de entrega. Antes de
abrir ao público, valide backup e restauração, privacidade, suporte e
integração das demais funcionalidades.
