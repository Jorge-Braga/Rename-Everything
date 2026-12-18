# Segurança e Boas Práticas

## Privacidade e Execução Offline

- O **Rename Everything** funciona **100% offline**.
- Não realiza conexões de rede, não coleta telemetria, não envia arquivos nem grava dados fora da pasta onde é executado (exceto um eventual `crash.log` local em caso de erro inesperado).

## Aviso do Windows Defender SmartScreen

Por ser um software gratuito distribuído sem certificado pago de assinatura digital (*Code Signing*), o Windows pode exibir a tela azul do **SmartScreen** (*"O Windows protegeu o computador"*) na primeira execução em um novo computador.

Para executar com segurança:
1. Verifique o hash **SHA-256** do arquivo baixado comparando com o arquivo `SHA256SUMS.txt` publicado na página de *Releases* do GitHub;
2. No PowerShell, execute:
   ```powershell
   Get-FileHash .\RenameEverything-Portable-win-x64.zip -Algorithm SHA256
   ```
3. Na tela do SmartScreen, clique em **Mais informações** → **Executar assim mesmo**.

Alternativamente, você pode auditar o código-fonte aberto e compilar o executável localmente com o script `build-portable.ps1`.

## Recomendações ao Renomear Arquivos em Massa

- Sempre revise a tabela de **Visualização / Prévia** (especialmente itens destacados em vermelho indicando conflitos ou nomes inválidos) antes de clicar em **Aplicar alterações**.
- O aplicativo conta com **Desfazer na prévia (`Ctrl+Z`)**, **Desfazer no disco** (para o último lote aplicado) e renomeação segura em duas fases, mas **fazer backup antes de grandes lotes** continua sendo uma boa prática essencial.

## Reportando Problemas

Caso encontre algum bug ou falha de segurança, abra uma *Issue* no repositório oficial no GitHub descrevendo os passos para reproduzir o problema.
