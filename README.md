# Rename Everything (Renomear Tudo — Edição Moderna)

Utilitário leve, portátil, offline e gratuito para **renomeação de arquivos em lote no Windows (10/11)**, escrito do zero em **C# / .NET 8 (Windows Forms)**.

> **Inspiração e Créditos:** Este projeto foi idealizado por **Jorge Braga** e desenvolvido com o auxílio de **Antigravity (Google DeepMind)**, como uma reimplementação independente inspirada no clássico freeware **Renomear Tudo (v2.0, 2004–2006)** criado por **Daniel Saraiva Leite**. Veja [NOTICE.md](NOTICE.md) para detalhes completos de atribuição e independência.

---

## Principais Recursos

- **Permanece aberto após cada lote:** ao contrário do programa clássico descontinuado, não fecha após renomear — atualiza a lista automaticamente para você encadear o próximo lote (com opção de limpar a lista após aplicar).
- **Pré-visualização contínua e ao vivo (sem troca de tela):** painel fixo sempre visível com divisor ajustável, destacando em **azul** o efeito em tempo real enquanto você digita, em **verde** as regras confirmadas e em **vermelho** nomes inválidos ou duplicados.
- **Layout flexível:** alterne com um clique entre **Prévia abaixo** ou **Prévia ao lado** (`◫ Prévia ao lado`).
- **Todas as ferramentas clássicas de renomeação:**
  - **Arquivos selecionados:** arrastar e soltar (*Drag & Drop*) de arquivos e pastas, ordenação por coluna, ordem ascendente/descendente/aleatória, reordenação manual e inclusão recursiva de pastas com filtro de extensão e atributos.
  - **Substituir:** localizar/substituir (todas ou primeira ocorrência, case-sensitive), alterar ou substituir na extensão, substituir caractere por posição específica e 5 modos de Maiúsculas/Minúsculas (incluindo exceção de preposições via `stoplist.txt`).
  - **Inserir:** prefixo, sufixo ou posição específica com texto livre ou datas (atual e data do arquivo).
  - **Eliminar:** remoção de subsequência por posição ou caractere delimitador, além de espaços, espaços duplicados, acentuação e números.
  - **Padrão indexado:** numeração sequencial (1 a 5 dígitos), valor inicial, incremento e prefixo/sufixo com a tag `<atual>`.
  - **MP3 (ID3v1 e ID3v2):** renomeação por tags `<Titulo>`, `<Artista>`, `<Album>`, `<Genero>`, `<Ano>`, `<Comentario>` e `<Numero>`, com sanitização automática para nomes válidos no Windows.
  - **Expressões Regulares:** motor compatível com sintaxe Perl/Boost (incluindo templates `.rgx` salváveis/carregáveis).
  - **Listagem:** exportação da lista de arquivos selecionados (caminho completo, nome+extensão ou somente nome) para `.txt` ou área de transferência.
- **Segurança ao renomear:**
  - **Renomeação em duas fases:** evita conflitos falsos em trocas cruzadas (`A → B`, `B → A`) e alterações apenas de maiúsculas/minúsculas no NTFS.
  - **Desfazer multinível na prévia (`Ctrl+Z`)** e **Desfazer no disco** para reverter o último lote aplicado.
  - **100% offline e sem telemetria.**

---

## Como Instalar / Usar em Outro PC (Windows 10/11 64-bit)

Não é necessário instalador nem instalar o .NET separadamente na versão portátil!

1. Acesse a aba **[Releases](../../releases)** aqui no GitHub e baixe o arquivo `RenameEverything-Portable-win-x64.zip` (ou copie a pasta portátil gerada pelo script `build-portable.ps1`).
2. Extraia o conteúdo do `.zip` para qualquer pasta de sua preferência (ex.: `C:\Ferramentas\RenameEverything` ou um pendrive).
3. Mantenha o arquivo `RenameEverything.exe` junto com `stoplist.txt` e a pasta `Templates\`.
4. Dê dois cliques em **`RenameEverything.exe`** (você pode criar um atalho na Área de Trabalho ou fixar na Barra de Tarefas).

> **Sobre o aviso do Windows SmartScreen:** por ser um projeto comunitário gratuito sem certificado pago de assinatura digital, o Windows pode exibir *"O Windows protegeu o computador"* na primeira execução. Clique em **Mais informações → Executar assim mesmo**. Você também pode validar o hash SHA-256 em `SHA256SUMS.txt` (veja [SECURITY.md](SECURITY.md)).

---

## Como Compilar a Partir do Código-Fonte

Pré-requisito: [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) no Windows.

### Compilação rápida (usa o .NET Desktop Runtime instalado)
```powershell
dotnet build RenameEverything.csproj -c Release
```

### Gerar versão portátil autossuficiente (roda em qualquer PC Windows 64-bit sem .NET instalado)
```powershell
powershell -ExecutionPolicy Bypass -File .\build-portable.ps1
```
O script gera na pasta `release/`:
- `release/RenameEverything-Portable-win-x64/` (pasta pronta para copiar)
- `release/RenameEverything-Portable-win-x64.zip` (arquivo compactado para distribuição)
- `release/SHA256SUMS.txt` (hash de verificação de integridade)

---

## Roadmap (Melhorias Futuras)

- [ ] **Modernização do layout:** visual mais moderno (tema claro/escuro, ícones vetoriais e melhorias de ergonomia).
- [ ] **Suporte multilíngue instantâneo (i18n):** seletor com bandeirinhas na barra superior para alternar o idioma da interface em tempo real entre **Português (BR)**, **Inglês**, **Espanhol**, **Italiano**, **Francês** e **Chinês**, salvando a preferência do usuário.

---

## Licença

Este projeto é distribuído sob a **Licença de Uso Livre Não-Comercial** descrita em [LICENSE.md](LICENSE.md):

- **Sempre livre e gratuito** para uso pessoal, educacional, acadêmico e sem fins lucrativos, inclusive estudo, modificação e compartilhamento sob os mesmos termos.
- **Uso comercial somente mediante autorização expressa por escrito** do mantenedor (Jorge Braga).
- Software fornecido **"no estado em que se encontra" (AS IS)** — recomenda-se manter backups antes de renomear grandes lotes de arquivos.
