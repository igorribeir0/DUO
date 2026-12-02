# Run locally from the repository root. This rotates the LOCAL admin authenticator.
# Never share the printed setup key, QR or codes. Do not run in production.
$ErrorActionPreference = 'Stop'
$project = Join-Path $PSScriptRoot '..\backend\Duo.Api\Duo.Api.csproj'
if (-not (Test-Path $project)) { throw 'Projeto Duo.Api nao encontrado.' }
$entered = Read-Host 'Cole o ID da SUA conta (Minha conta > Identificador)'
$owner = [Guid]::Empty
if (-not [Guid]::TryParse($entered, [ref]$owner) -or $owner -eq [Guid]::Empty) { throw 'ID invalido.' }
$bytes = New-Object byte[] 20
$rng = [System.Security.Cryptography.RandomNumberGenerator]::Create()
try { $rng.GetBytes($bytes) } finally { $rng.Dispose() }
$alphabet = 'ABCDEFGHIJKLMNOPQRSTUVWXYZ234567'
$builder = New-Object System.Text.StringBuilder
for ($i = 0; $i -lt 160; $i += 5) {
    $value = 0
    for ($j = 0; $j -lt 5; $j++) {
        $pos = $i + $j
        $index = [int][Math]::Floor($pos / 8)
        $bit = ($bytes[$index] -shr (7 - ($pos % 8))) -band 1
        $value = ($value -shl 1) -bor $bit
    }
    [void]$builder.Append($alphabet[$value])
}
$secret = $builder.ToString()
function Set-LocalSecret([string]$name, [string]$value) {
    & dotnet user-secrets set $name $value --project $project
    if ($LASTEXITCODE -ne 0) { throw "Falha ao configurar $name" }
}
Set-LocalSecret 'Duo:Admin:Enabled' 'false'
Set-LocalSecret 'Duo:Admin:OwnerUserId' $owner.ToString()
Set-LocalSecret 'Duo:Admin:TotpSecret' $secret
Write-Host ''
Write-Host 'No autenticador, adicione uma conta manual baseada em tempo (TOTP, 6 digitos, 30 segundos).'
Write-Host 'Nome: DUO Admin Local'
Write-Host "Chave de configuracao (NAO COMPARTILHE): $secret"
Read-Host 'Depois de cadastrar a chave no seu celular, pressione Enter' | Out-Null
Set-LocalSecret 'Duo:Admin:Enabled' 'true'
[Array]::Clear($bytes, 0, $bytes.Length)
$secret = $null
Write-Host 'Configuracao local concluida. Reinicie o backend e entre novamente. Nao envie print desta tela.'
