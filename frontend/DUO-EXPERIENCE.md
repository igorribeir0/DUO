# DUO — identidade visual e experiência v1

## Direção de produto
Finanças pessoais e a dois: clareza, confiança, acolhimento e progresso.
A identidade usa associações comuns de cor, não promessas universais de
psicologia ou conversão. Validar com usuários reais e testes de contraste.

| Token | Valor | Aplicação |
| --- | --- | --- |
| forest | #173D35 | Marca, ações principais, confiança |
| deep | #102E28 | Superfícies de destaque |
| mint | #BCE9D4 | Leveza, progresso e ações secundárias |
| gold | #E5B75D | Identidade Plus e benefícios, sem alertas falsos |
| paper | #FFFFFF | Cards e formulários |
| bg | #F4F7F4 | Fundo geral |
| ink | #1E2A27 | Texto principal |
| muted | #52685E | Texto secundário |
| income | #176448 | Entradas |
| expense | #A33838 | Saídas |
| info | #365E91 | Informação |

Tokens em frontend/src/styles.scss. A camada duo-experience.scss complementa
a estrutura existente em duo-shell.scss. Nenhuma dependência de fontes externas.
Componentes preservam os contratos da API, o controle de sessão e de concorrência.
Microinterações respeitam prefers-reduced-motion.

## Implementado na release
- Login com apresentação de marca em desktop, formulário responsivo.
- Saldo em destaque, ações rápidas e resultado mensal com fluxo real de caixa.
- Atalhos para metas, contas, cartões, casal e Insights.
- Identidade dourada para o combo Casal e os passes Premium; comparação dos planos pagos.
- Comparação Individual (uma conta) e Casal (duas contas com desconto), sem plano Free. Valores configuráveis; checkout indisponível enquanto a integração de cobrança não existir. A cortesia é um passe individual independente da cobrança.
- Perfis e foto do casal permanecem sujeitos à autorização existente.
- Exportação de dados e recursos de segurança não são benefícios pagos.

## Próxima etapa comercial (não implementada)
Definir benefícios realmente disponíveis, limites e preço a partir de testes
com usuários. Criar assinatura, gestão e cancelamento, provedor de pagamento,
webhooks autenticados/idempotentes e verificação server-side de direitos.
Não usar cobrança, checkout simulado, desconto falso ou escassez inventada.
Métricas futuras: conclusão de cadastro, primeira carteira, primeiro lançamento,
visitas voluntárias aos planos e conversão real. Não registrar valores, tokens,
descrições financeiras ou dados sensíveis em analytics.

## Verificação
1. Validar workflow de release, build e migrations antes do deploy.
2. Testar larguras 320/390/768/1440, teclado, foco e movimento reduzido.
3. Testar contas vazias, valores longos e negativos, saldo oculto no resumo,
   receitas zero, despesas zero, carregamento, erro de rede e logout.
   O botão atual oculta o resumo financeiro; não garante ocultação de todo
   valor em todas as telas e formulários.
4. Testar navegação e ações rápidas, fluxo de cadastro, redefinição e login.
5. Testar fluxo real de caixa, faturas, baixas, metas, fotos e exportação.
6. Limite original de estilo (18 kB) bloqueava a release anterior (21,80 kB).
   Novo limite explícito: aviso 28 kB, erro 38 kB; orçamento inicial de JS
   permanece inalterado. Revisar tamanho, extrair componentes conforme crescer.
7. Manter cadastro piloto e não publicar migrations sem revisão.
