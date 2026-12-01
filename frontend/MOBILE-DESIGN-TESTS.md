# Validação da identidade visual e experiência mobile

## Executar
Com a API existente na porta 7043, execute na pasta frontend:
```powershell
npx ng build
npx ng serve --proxy-config proxy.conf.json
```

## Checklist manual
- [ ] Login e cadastro continuam funcionando.
- [ ] Dashboard apresenta saldo, receitas e despesas reais.
- [ ] Ocultar/mostrar saldo total funciona; demais valores continuam visíveis.
- [ ] Gráfico por categoria coincide com os dados da API; testar mês sem despesas e categorias com nomes longos.
- [ ] Abrir todos os atalhos e testar edição, exclusão e transferência no extrato.
- [ ] Acessar Casal, atualizar permissões e resumo compartilhado.
- [ ] Abrir Empréstimos e histórico; confirmar ações existentes.
- [ ] Testar telas de 320, 375, 390 e 430 px, desktop e teclado.
- [ ] Verificar barra inferior, rolagem, teclado virtual e áreas seguras no Safari do iPhone.
- [ ] Verificar marca e favicon.
- [ ] Confirmar que a barra não encobre os últimos controles e que todos os botões têm rótulos claros.

## Escopo e limitações
Somente frontend. Nenhuma dependência externa, mudança de esquema ou credencial.
O botão de ocultar saldo é uma conveniência visual do cartão, não uma proteção de privacidade; os demais dados pessoais continuam visíveis e os controles de compartilhamento do casal não mudaram.
O gráfico utiliza despesasByCategory (expensesByCategory) do dashboard do mês atual; não há gráfico de evolução histórica nem filtro do mês no dashboard nesta entrega.
O orçamento explícito de CSS de componente foi ajustado para 12 kB de aviso e 18 kB de erro. É desejável modularizar o shell em uma etapa futura.
A marca vetorial é um primeiro conceito; manifesto, ícones PNG de instalação, PWA e deploy ainda não fazem parte da entrega.
Compilação, revisão visual e testes em dispositivos reais pendentes.
