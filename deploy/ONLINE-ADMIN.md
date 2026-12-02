# Administração online DUO — ativação controlada

Acesso administrativo é negado por padrão. O domínio público não autoriza
/api/admin mesmo com JWT de proprietário. O código exige, em produção,
admin.duolei.com.br, JWT RS256 válido do Cloudflare Access (issuer, audience,
expiração, type=app e email autorizado), JWT da conta DUO proprietária,
senha atual, TOTP e sessão administrativa de cinco minutos para operações.
A chave de assinatura é obtida do JWKS do team domain configurado, sem
seguir redirecionamentos. Não usar Development na produção.

## Configuração externa (ainda não realizada)
1. Adicionar admin.duolei.com.br ao Railway e configurar DNS proxied no
   Cloudflare, com certificado válido e Full (strict).
2. Criar aplicação self-hosted Cloudflare Access para TODO esse hostname,
   política Allow somente para a identidade do proprietário, MFA forte
   (preferencialmente chave de segurança) e sem Bypass. Obter team domain
   e AUD. Conferir que o proxy envia Cf-Access-Jwt-Assertion ao origin.
3. Configurar as variáveis abaixo no Railway, em interface privada.
   Não enviar segredos, token Access ou TOTP pelo chat.

   Duo__Admin__Enabled=true
   Duo__Admin__OnlineEnabled=true
   Duo__Admin__OwnerUserId=<GUID da conta proprietária ativa>
   Duo__Admin__AccessIssuer=https://<team>.cloudflareaccess.com
   Duo__Admin__AccessAudience=<AUD da aplicação, 64 hex>
   Duo__Admin__AccessEmail=<identidade única permitida no Access>
   Duo__Admin__TotpSecret=<base32 aleatório de pelo menos 20 bytes>
   Duo__Admin__AuditDirectory=/data/admin-audit
   Duo__Admin__AllowCourtesyPasses=true
   Duo__Admin__AllowAccountMaintenance=false

   A imagem inicializa /data/admin-audit com permissões 0700, executando
   depois como usuário não-root. O volume deve estar montado. Não reutilizar
   o segredo local de testes. Criar o segredo em dispositivo confiável,
   cadastrar no autenticador e guardar em local protegido. TOTP sozinho
   não substitui a política Access e MFA. Uma réplica de aplicação apenas:
   sessão, prevenção de replay TOTP e limite de tentativas são em memória.
4. Validar rejeição no domínio público, domínio Railway e host forjado,
   JWT inexistente/adulterado, AUD/issuer/email incorretos, token expirado,
   usuário não proprietário, código TOTP repetido, sessão expirada,
   reinício, concorrência e falha de gravação da auditoria.
5. Testar concessão/revogação de cortesia em contas de teste, sem cobrança,
   e validar privacidade do histórico financeiro. Manter manutenção de
   credenciais desabilitada em produção até revisão independente.

O arquivo de auditoria persiste no volume, mas não é imutável frente a
administradores do host. Monitorar o limite de 10 MiB, exportar e rotacionar
de maneira protegida, com retenção e backup. Não habilitar online antes de
verificar os controles acima. Este código não configura a conta Cloudflare.
