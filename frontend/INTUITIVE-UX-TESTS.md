# DUO — validação da experiência de uso

## Objetivo
Separar as tarefas diárias sem modificar os contratos da API, os dados ou as permissões. Início mostra um resumo; Finanças oferece Extrato, Carteiras e Categorias; Empréstimos separa registros em aberto, aguardando confirmação e histórico.

## Testes locais
Com o backend na porta 7043, execute na pasta frontend:
```powershell
npm ci
npm run build
npm start -- --proxy-config proxy.conf.json
```

- [ ] Entrar e sair; verificar o dashboard.
- [ ] Abrir as três seções de Finanças. O extrato não deve duplicar as movimentações recentes da página inicial.
- [ ] Criar receita/despesa a partir de Início e Extrato; verificar formulário dedicado, valor primeiro e observações opcionais.
- [ ] Criar carteira na seção Carteiras e categoria na seção Categorias.
- [ ] Editar/excluir movimentação, transferir e cancelar transferência.
- [ ] Verificar saldo, gráfico e dados após salvar; testar falha de rede e erro de validação.
- [ ] Abrir Casal, consultar resumo autorizado, ajustar privacidade e testar convites.
- [ ] Abrir empréstimos em aberto, pendentes e histórico. Criar empréstimo e conferir a seção Pendentes. Confirmar, rejeitar, devolver, perdoar e cancelar conforme o papel do usuário.
- [ ] Conferir os atalhos e o contador de confirmações pendentes. Testar navegação, teclado e rolagem no iPhone e desktop.

## Limitações
Mudanças exclusivamente no frontend. As listas e o contador de empréstimos usam os registros já carregados (até 100); não representam um total ilimitado do banco. O Início mostra até três carteiras e quatro movimentações recentes; as listas continuam acessíveis nas telas dedicadas. O PWA e o Dockerfile anteriores permanecem. Não houve deploy, alteração de credenciais ou mudança nas regras financeiras. Compilação e teste visual ainda pendentes.
