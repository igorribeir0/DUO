# PULSO DIGITAL — protótipo de loja digital

Nome provisório, ainda sem validação de marca. Landing page responsiva com identidade visual própria, filtro de categorias, busca e detalhes de ferramentas educacionais. Não coleta dados, não realiza vendas e não oferece sinais de apostas ou recomendações financeiras.

## Rodar localmente

Node.js 24; sem dependências externas.

```bash
node --test
node server.mjs
```

Abra http://localhost:8080. Rotas de saúde: /health e /ready.

## Produção

Antes de publicar: confirmar nome comercial, produtos, regras legais aplicáveis, termos, privacidade, reembolso e aprovação do checkout. Não conectar ao banco DUO. Manter o serviço independente e o endereço provisório Railway. O novo domínio próprio será configurado quando o titular informar o endereço escolhido; não reutilizar automaticamente o domínio do DUO. Manter dados e infraestrutura anteriores intactos. Não apagar dados sem backup validado. A loja não possui checkout nem entregas reais nesta versão.

## Validação e transição

A suíte inclui testes de catálogo e HTTP. O workflow CI roda os testes, valida a sintaxe e verifica o container. A prévia tem noindex e robots.txt. O script /duo-sw.js desregistra o worker antigo sem apagar dados do navegador. O corte do domínio deve ser feito somente depois de validar o build, preservar o banco e configurar o isolamento de segredos. Os testes não substituem uma verificação em navegadores reais.

## Planos demonstrativos

A área de planos contém quatro cartões: mensal, semestral, anual e configuração assistida (taxa única). Valores previstos: mensal R$ 47,90; semestral R$ 239,90; anual R$ 399,90; configuração assistida R$ 39,90. Todos os botões de pagamento permanecem desabilitados. Os planos semestral e anual equivalem a R$ 39,98 e R$ 33,33 por mês, respectivamente, considerando o preço total do período. Layout responsivo com 4, 2 ou 1 coluna(s).

## Proteções da aplicação

CSP restritiva, bloqueio de framing, Permissions-Policy, CORP, COOP, no-referrer, HSTS na produção HTTPS, limites de tempo e lista explícita de arquivos públicos. Sem formulários, rastreadores próprios ou acesso ao banco. A hospedagem pode manter registros técnicos. O Dockerfile executa a suíte antes de produzir a imagem final; o runtime não inclui os arquivos de teste. Antes de vendas, publicar identificação legal do fornecedor, termos, política de privacidade e revisar requisitos aplicáveis. Não é auditoria independente nem garantia de anonimato.

## Registro interno de nomenclatura

Nome solicitado para o serviço esportivo proposto: **Tips Exclusivas de Apostas Esportivas**. Trata-se de uma denominação de planejamento, não de um produto disponível. Não incluir na oferta comercial, publicidade ou checkout enquanto não houver confirmação jurídica de permissibilidade.

## Navegação e acessibilidade

Menu responsivo com abertura por botão, fechamento via Escape e links para todas as seções. Contagem de resultados e limpeza de filtros. A navegação e os controles interativos ainda exigem validação em navegador real; a suíte HTTP verifica a presença do markup.

## Identidade dos planos na prévia

Básico (mensal), VIP (semestral), Elite (anual) e configuração assistida opcional. Preços demonstrativos anteriores preservados; destaque visual no VIP, maior economia por mês no Elite. O título público descreve as ferramentas educacionais efetivamente presentes. Não há contratação, grupos VIP ativos, depoimentos ou desempenho fictício apresentado como real.

A demonstração de partidas fictícias foi retirada a pedido do titular. A página mantém apenas o catálogo, planos e informações de disponibilidade, sem teste gratuito ou contratação ativa.

## FAQ e comunicação

FAQ reduzido a três perguntas. Notificações pelo WhatsApp são uma proposta ainda não implementada, condicionada à autorização de recebimento e à validação do serviço. Nenhum número, bot, envio automatizado ou cobrança foi configurado nesta etapa. As informações de privacidade permanecem em seção separada.
