# DUO — validação do frontend MVP

## Executar localmente

Em um terminal, na pasta backend, com os User Secrets já configurados:

```powershell
$env:ASPNETCORE_ENVIRONMENT = "Development"
dotnet run --project Duo.Api --no-launch-profile --urls "https://localhost:7043"
```

Em outro terminal, na pasta frontend:

```powershell
npm ci
npx ng build
npx ng serve --proxy-config proxy.conf.json
```

Abra http://localhost:4200. O proxy com certificado local não validado é exclusivo do desenvolvimento.

## Checklist manual (pendente de execução)

Use contas e valores fictícios; não use dados financeiros reais neste piloto.

- [ ] Cadastro válido e inválido; e-mail duplicado; login e logout.
- [ ] Criar carteira com saldo inicial e categoria de receita/despesa.
- [ ] Registrar receita e despesa; verificar saldo e resumo mensal.
- [ ] Consultar extrato por mês, inclusive mês vazio e paginação.
- [ ] Criar convite com uma conta nova; aceitar com outra conta nova.
- [ ] Cancelar convite pendente; testar convite próprio e expirado.
- [ ] Salvar privacidade e conferir que cada conta mantém seus próprios dados.
- [ ] Criar empréstimo de dois ou mais itens; confirmar/rejeitar pela conta devedora; cancelar pendente pela credora.
- [ ] Registrar devolução e perdão parciais; verificar histórico e saldo restante.
- [ ] Bloquear valor maior que o saldo e ações indevidas; verificar novamente via API.
- [ ] Conferir que uma terceira conta não acessa empréstimos nem carteiras alheias.
- [ ] Testar sessão expirada, falha de rede e atualização após uma operação de resultado incerto.
- [ ] Testar navegação e formulários em tela estreita, Safari/iPhone e desktop.

## Limitações

- Sem alteração de esquema, backend ou segredos nesta branch.
- O frontend mantém JWT apenas em memória; recarregar a página requer login.
- Preferências de privacidade são salvas, mas não existe consulta financeira compartilhada do parceiro.
- Empréstimos são controle de dívidas; não alteram automaticamente carteiras.
- Convite é compartilhado manualmente; se o código for perdido, é possível cancelar e gerar outro.
- Lista de empréstimos carrega até 100 registros; extrato é paginado.
- Sem edição/exclusão de lançamentos, transferências, desvinculação de casal já aceito, recuperação de senha, confirmação de e-mail ou PWA/deploy nesta entrega.
- Bloqueio de envio concorrente na interface não substitui idempotência do servidor. Em caso de erro de rede, confira o histórico antes de repetir.
- Compilação e testes locais ainda pendentes.
