# DUO — operação antes da cobrança

## Configuração segura
Mantenha Duo__Billing__Enabled=false, Duo__Billing__RequireSubscription=false e Duo__Billing__AllowLivePayments=false até teste e aprovação Stripe. Não abra cadastro comercial sem aprovação do gate de lançamento. Mantenha Duo__Admin__OnlineEnabled=false até Cloudflare Access configurado e testado. Nunca usar Development na produção.

## Recursos internos
As três migrations PublicReleaseV1, PlanningSupportV1 e ReminderPreferencesV1 estão versionadas. A CI não gera migrations nem escreve no repositório; deve validar o commit final, a atualização de banco descartável, a preservação de registros e a ausência de diferenças de modelo. O smoke test inclui contas, metas, cartões, insights, isolamento, orçamento, exportação, suporte, cortesia, exclusão e bloqueio administrativo. A presença de testes não equivale a um resultado aprovado.
Lembretes opcionais por e-mail: Duo__Reminders__Enabled=true somente com Resend funcional e teste de entrega. Envio diário genérico após 09h, horário de São Paulo, se houver conta pendente nos próximos três dias. Conta confirmada e opt-in obrigatório. Não enviar descrições nem valores. Claim diário persistido impede repetição, inclusive após reinício. Uma falha pode perder o lembrete daquele dia; não é sistema de alerta garantido. Limite 50 destinatários por ciclo de 15 minutos; monitorar capacidade e custo.
Exclusão: pedido com senha, cancelável enquanto aberto. Admin autentica com senha e TOTP e justificativa, confirma protocolo. Duo__Admin__AllowAccountErasure=false por padrão. Exclusão individual exige ausência de dependências compartilhadas ou de cobrança e armazenamento de fotos disponível. Não apaga registros de terceiros, auditoria externa ou backups. Casos complexos exigem decisão de retenção e tratamento assistido, não um DELETE genérico.
Relatórios: Excel nativo e impressão/salvar PDF pelo navegador. Não confundir PDF de impressão com arquivo PDF gerado no backend.
 
## Verificação antes do deploy
- CI do commit final com todas as migrations no Git; testes automatizados e HTTP, incluindo admin local, cortesia, exclusão e lembretes desativados.
- Testes manuais em 320/390/768/1440 px, Safari/iOS e teclado: cadastro, verificação, login, relatórios, fotos e modo casal. Testar falha de rede e logout.
- Backup e restauração do PostgreSQL, chaves, fotos e auditoria. Migração por SQL idempotente revisado ou EF bundle em execução operacional autenticada; não iniciar aplicação com schema pendente.
- Revisar termos e privacidade conforme LEGAL-REVIEW.md. Não publicar minutas com placeholders.
- Testar Resend real, Cloudflare Access e Stripe sandbox separadamente; não ativar cobranças reais.
- Testar suporte e canal de contato externo. Aprovar preços, titular e procedimentos de reembolso e incidentes.
- Somente depois promover a release. Não fazer downgrade destrutivo de schema ao restaurar imagem anterior.
