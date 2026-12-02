# PULSO LABS — protótipo de loja digital

Nome provisório, ainda sem validação de marca. Landing page responsiva com identidade visual própria, filtro de categorias, busca e detalhes de ferramentas educacionais. Não coleta dados, não realiza vendas e não oferece sinais de apostas ou recomendações financeiras.

## Rodar localmente

Node.js 24; sem dependências externas.

```bash
node --test
node server.mjs
```

Abra http://localhost:8080. Rotas de saúde: /health e /ready.

## Produção

Antes de publicar: confirmar nome comercial, produtos, regras legais aplicáveis, termos, privacidade, reembolso e aprovação do checkout. Não conectar ao banco DUO. Preservar o serviço e domínios do Railway, remover comando de pré-deploy .NET, isolar variáveis e volumes e manter os dados existentes intactos. Não apagar dados sem backup validado. A loja não possui checkout nem entregas reais nesta versão.

## Validação e transição

A suíte inclui testes de catálogo e HTTP. O workflow CI roda os testes, valida a sintaxe e verifica o container. A prévia tem noindex e robots.txt. O script /duo-sw.js desregistra o worker antigo sem apagar dados do navegador. O corte do domínio deve ser feito somente depois de validar o build, preservar o banco e configurar o isolamento de segredos. Os testes não substituem uma verificação em navegadores reais.

## Planos demonstrativos

A área de planos contém quatro cartões: mensal, semestral, anual e configuração assistida (taxa única). Valores previstos: mensal R$ 47,90; semestral R$ 497,00; anual R$ 897,00; configuração assistida R$ 39,90. Todos os botões de pagamento permanecem desabilitados. Não se anunciam descontos nos planos longos. Layout responsivo com 4, 2 ou 1 coluna(s).

## Proteções da aplicação

CSP restritiva, bloqueio de framing, Permissions-Policy, CORP, COOP, no-referrer, HSTS na produção HTTPS, limites de tempo e lista explícita de arquivos públicos. Sem formulários, rastreadores próprios ou acesso ao banco. A hospedagem pode manter registros técnicos. O Dockerfile executa a suíte antes de produzir a imagem final; o runtime não inclui os arquivos de teste. Antes de vendas, publicar identificação legal do fornecedor, termos, política de privacidade e revisar requisitos aplicáveis. Não é auditoria independente nem garantia de anonimato.
