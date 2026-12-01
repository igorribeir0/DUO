# DUO — piloto online no Railway

## Arquitetura
Um único serviço Docker hospeda Angular (wwwroot) e ASP.NET Core 10. API e interface compartilham domínio, sem CORS ou proxy de desenvolvimento na produção. O PostgreSQL existente permanece separado. Nenhuma migração automática ou nova infraestrutura de dados é criada.

## Antes do deploy
1. Teste a branch localmente. Backend: dotnet build, dotnet test, dotnet run --project Duo.Api --no-launch-profile --urls "https://localhost:7043" (Development).
2. Frontend: npm ci, npm run build, npm start -- --proxy-config proxy.conf.json. Use npm run build/start, não apenas ng build/serve, para gerar os PNGs.
3. Confirme que o banco já possui todas as migrations existentes. Faça backup antes de colocar dados reais no piloto.
4. Crie as duas contas do piloto pelo ambiente local de Development conectado ao banco escolhido; use e-mails próprios e senhas únicas. Confirme login, vínculo e isolamento. Não reutilize as senhas de teste.
5. Revise o PR, aguarde compilação e testes, e só então integre à main.

## Railway
No projeto que já possui o Postgres, crie um novo serviço a partir do repositório GitHub DUO. Branch main, root directory / (raiz do repositório), Dockerfile da raiz, sem comando de build/start personalizado. Não recrie o Postgres.
Defina as variáveis no serviço da aplicação (não no GitHub e não no serviço Postgres):
- ASPNETCORE_ENVIRONMENT = Production
- Duo__BehindHttpsProxy = true (somente para o serviço atrás da terminação TLS do Railway)
- Duo__AllowRegistration = false
- ConnectionStrings__DefaultConnection = Host=${{Postgres.PGHOST}};Port=${{Postgres.PGPORT}};Database=${{Postgres.PGDATABASE}};Username=${{Postgres.PGUSER}};Password=${{Postgres.PGPASSWORD}};SSL Mode=Require
  Use a referência privada do Postgres no mesmo ambiente. Se a senha contiver delimitadores de connection string, configure o valor com escape adequado do Npgsql. Não envie a senha ao chat.
- Jwt__Key = uma chave aleatória de pelo menos 32 bytes em Base64, nova para produção. Gere localmente e cole diretamente no Railway, sem registrar no repositório.
- Jwt__Issuer = DUO
- Jwt__Audience = DUO.Web
- Jwt__ExpirationMinutes = 30

PowerShell para gerar chave (o valor vai direto para a área de transferência, limpe-a após colar):
```powershell
$key = New-Object byte[] 32
$rng = [System.Security.Cryptography.RandomNumberGenerator]::Create()
$rng.GetBytes($key)
[Convert]::ToBase64String($key) | Set-Clipboard
$rng.Dispose()
Remove-Variable key,rng
```

Configure Healthcheck Path = /ready. O Dockerfile escuta na variável PORT fornecida pelo Railway, com fallback 8080. Em Networking > Public Networking gere o domínio HTTPS e confirme a porta. Não adicione domínio público ao banco para esta finalidade; mantenha o serviço acessível pela rede privada. A porta pública existente do Postgres pode ser necessária para desenvolvimento local; revise/remova quando não precisar dela.

## Smoke test
- GET /health: 200; GET /ready: 200 somente quando o banco conecta e não há migrations pendentes.
- GET /: Angular; GET /manifest.webmanifest: JSON; GET /icons/duo-180.png e /icons/duo-512.png: PNG.
- GET /api/auth/me sem token: 401. POST /api/auth/register com dados válidos em produção: 403.
- Login com contas provisionadas, movimentações fictícias, transferências, empréstimos e privacidade entre contas.
- Conferir que endpoints privados não são armazenados (Cache-Control: no-store) e que /api inexistente retorna 404.
- Safari iPhone: abrir domínio HTTPS, Compartilhar, Adicionar à Tela de Início (ativar Abrir como App se aparecer), confirmar. Abrir o ícone DUO; testar navegação e login.
- Sem internet: não deve exibir dados financeiros antigos em cache persistente do PWA. O worker só fornece uma mensagem de conexão quando a navegação inicial falha.

## Limitações antes da abertura ao público
PWA online-first: sem persistência offline, sem push e sem sincronização em segundo plano. JWT permanece em memória; recarregar/encerrar o app exige login. O cadastro público fica fechado por padrão; provisionamento do piloto pelo Development. As contas existentes no banco continuam válidas (inclusive teste); desative/remova contas de teste com segurança antes de exposição pública. Não há recuperação de senha, confirmação de e-mail nem administração de usuários pronta. O rate limiter por IP pode compartilhar o IP do proxy Railway; revisar proxies confiáveis e limites antes de escalar. O flag BehindHttpsProxy presume terminação TLS confiável; não habilitar em hospedagem HTTP pública direta. Não é auditoria de segurança. Testes do container, deploy real, domínio, backup e teste Safari ainda pendentes.
