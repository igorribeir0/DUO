# Personalização do DUO

## Testar sem migration
A branch feature/duo-personalization parte da main após merge do PR #13. Não contém o módulo de cartões (#14), que aguarda migration revisada e banco isolado. Use dotnet build, dotnet test e npm run build; iniciar backend em Development e frontend com proxy. Nenhuma alteração de esquema ou configuração Railway é necessária para testar localmente. Use contas fictícias e imagens que os participantes autorizem.

- Minha conta: selecionar uma foto, prévia, salvar, substituir, remover; avatar na saudação.
- Casal: escolher capa, prévia e salvar; ambos os membros veem a capa e os avatares; dias desde a vinculação no DUO (não é aniversário do relacionamento), copiar código do convite.
- Sem foto: iniciais e visual original. Falhas de mídia não impedem acesso financeiro.
- O navegador redimensiona para no máximo 960 px, converte em JPEG; arquivos originais até 12 MB. HEIC depende do navegador. Backend limita 512 KiB e 1200 px, decodifica e reencoda JPEG sem metadados, guarda no máximo um arquivo por perfil/casal. Não salva nome original.
- Fotos não são URLs públicas. GET /api/photos/me entrega somente as fotos próprias e, se houver vínculo atual entre dois usuários ativos, a capa e o avatar do parceiro. Exportação inclui foto própria e capa autorizada, não avatar do parceiro. Upload e delete protegidos por JWT e limite de requisições. Aviso antes de publicar foto visível ao parceiro. Ambos podem remover a capa. Encerramento revoga acesso e tenta remover a capa após commit; falhas de disco são logadas sem segredos, arquivo residual deve ser removido por rotina de manutenção. Fotos já exibidas podem permanecer até atualização/60s; não há revogação instantânea de cópias anteriores.
- Desenvolvimento: %LOCALAPPDATA%/DUO/private-photos (fora do Git e wwwroot). Dados não migram automaticamente para Railway. Produção fica desativada até configurar Duo__PhotoDirectory em volume privado persistente (por exemplo /data/photos). Confirmar acesso de escrita do usuário não root, backup protegido, quotas, retenção, revisão de privacidade e teste de deploy. Uma réplica; não é adequado a múltiplas réplicas sem armazenamento compartilhado e controle de concorrência. Não montar diretório público. Manter biblioteca de imagem atualizada.

## Checklist
1. Compilar backend/frontend. Testar com duas contas: foto do perfil A aparece para A e parceiro B atual; foto do casal aparece para ambos após atualizar. Remover/substituir, confirmar persistência após reinício local.
2. Encerrar vínculo; criar novo com C; C não deve receber a capa antiga nem avatar de B. B não pode obter fotos atuais de A; fotos antigas já vistas não podem ser recuperadas remotamente. Testar ID adulterado, JWT inválido, logout, corridas entre upload e encerramento.
3. Enviar arquivo não JPEG diretamente à API, corrompido, acima de 512 KiB ou maior que 1200 px: rejeitar. Verificar que servidor não serve SVG/HTML, metadados EXIF nem arquivo original. Testar PNG/JPG/WebP via interface, iPhone HEIC compatível, cancelamento e falha de rede. Testar data URLs e Blob URLs no Angular.
4. Exportar dados: próprias fotos em Base64, nenhuma foto de parceiro no export. Verificar sem foto e storage desativado.
5. Revisar layout desktop/iPhone, acessibilidade, tela de login, finanças, empréstimos e casal. Testar acessibilidade do seletor de arquivo. Verificar contador de dias e textos.
6. Não mesclar para produção até validação local. Não há migration. PR #14 separado e ainda não pronto; ao integrar cartões e personalização, reconciliar alterações de exportação e frontend, preservar ambos os módulos.

Os testes de build e integração não foram executados pelo assistente; a dependência nativa SkiaSharp deve ser validada em Windows e Linux/Railway. Nenhuma mudança de armazenamento/segredos na produção foi realizada.
