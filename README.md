# Rename Everything — Renomear Tudo (Edição Moderna WPF)

**Rename Everything** é um utilitário moderno, leve, portátil, **100% offline** e gratuito para **renomeação de arquivos em lote no Windows (10/11)** — uma reimplementação moderna e independente inspirada no clássico freeware **Renomear Tudo** (de Daniel Saraiva Leite), escrita do zero em **C# / .NET 8 (WPF)** unindo a simplicidade do programa original com prévia ao vivo e explorador de pastas integrado.

> **Inspiração e Créditos:** Idealizado e mantido por **Jorge Braga**, desenvolvido com o auxílio de **Antigravity (Google DeepMind)**, inspirado no clássico freeware **Renomear Tudo (v2.0, 2004–2006)** criado por **Daniel Saraiva Leite**. Consulte [NOTICE.md](NOTICE.md) para detalhes completos de atribuição e independência.

---

## Destaques da v4.0

- **Interface limpa com apenas dois botões principais (`✔ Aplicar` e `↩ Desfazer`):** zero botões intermediários *"Aplicar à Prévia"* — qualquer parâmetro alterado já atualiza a prévia instantaneamente!
- **Layout moderno de 3 painéis redimensionáveis:**
  - **Esquerda — Explorador de Pastas integrado:** clique em qualquer pasta para carregar instantaneamente na janela de arquivos (`Ctrl+Clique` para somar pastas), com filtro rápido de extensão, `Subpastas`, `Ocultos`, botão recolhível e divisores ajustáveis.
  - **Centro — Arquivos & Prévia ao Vivo:** lista unificada com checkbox individual por arquivo, **diff visual colorido por caractere**, busca, filtros (`Todos` / `Alterados` / `Conflitos`), edição manual com duplo clique (`F2`) e detecção de conflitos inclusive contra arquivos **já existentes no disco**.
  - **Direita — Regras / Ações:** 7 abas organizadas e limpas (`Substituir`, `Inserir`, `Eliminar`, `Indexar`, `MP3`, `EXIF`, `Regex`) com controles numéricos de setas (`◀` / `▶`, teclado `↑`/`↓` e roda do mouse).
  - **Troca de layout em 1 clique:** alterne entre layout lado a lado e **Prévia abaixo** — suas preferências de largura, tema e idioma são salvas em `settings.json`.
- **Tema Escuro & Tema Claro nativo (Fluent):** alternância instantânea (`☀ / 🌙`), inclusive na barra de título nativa do Windows 10/11.
- **6 idiomas com bandeirinhas vetoriais na barra superior:** clique na bandeirinha para alternar em tempo real entre **Português (BR)**, **English**, **Español**, **Italiano**, **Français** e **中文**.
- **Metadados EXIF de Fotos + MP3 ID3v1/v2:** renomeie fotos JPEG pela data real em que foram tiradas (`<ExifDataISO>`, `<ExifCamera>`, `<ExifResolucao>`) e músicas MP3 pelas tags ID3.
- **Permanece aberto após cada lote + Histórico de Desfazer no disco:** renomeação segura em duas fases (suporta trocas cruzadas e mudança apenas de maiúsculas/minúsculas) e múltiplos níveis de `↩ Desfazer` (`Ctrl+Z`).

---

## Como Baixar e Usar em Qualquer PC (Windows 10/11 64-bit)

Acesse a página de **[Releases](../../releases)** no GitHub e escolha a opção mais conveniente para o seu computador:

| Opção | Tamanho | Quando escolher |
| :--- | :---: | :--- |
| **Instalador Windows (`Setup.exe`)** | ~45 MB | **Recomendado para uso diário:** assistente tradicional (*Avançar → Instalar*), cria atalho na Área de Trabalho/Menu Iniciar, opção de menu de contexto no Explorador e desinstalador no Windows — **não precisa instalar o .NET**. |
| **Versão Portátil Completa (`Portable-win-x64.zip`)** | ~63 MB | **Sem instalação (pendrive/pasta):** baixe, extraia e execute — não precisa instalar nada. |
| **Versão Leve (`Lite-win-x64.zip`)** | ~170 KB | **Ultracompacta:** ideal se o seu computador já possui o **.NET 8 Desktop Runtime** instalado. |

### Passos
1. Extraia o `.zip` em qualquer pasta de sua preferência (ou pendrive), mantendo `RenameEverything.exe` junto de `stoplist.txt` e da pasta `Templates\`.
2. Dê dois cliques em **`RenameEverything.exe`**.
3. Na primeira execução em um PC novo, se o **Windows Defender SmartScreen** exibir alerta (comum em softwares gratuitos sem certificado pago), clique em **Mais informações → Executar assim mesmo**. Você pode conferir a integridade pelo arquivo `SHA256SUMS.txt` (veja [SECURITY.md](SECURITY.md)).

---

## Como Compilar a Partir do Código-Fonte

Pré-requisito: [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) no Windows.

```powershell
# Compilação rápida (Release)
dotnet build RenameEverything.csproj -c Release

# Gerar os dois pacotes de distribuição (Portátil Completa + Leve + SHA256SUMS.txt)
powershell -ExecutionPolicy Bypass -File .\build-portable.ps1 -Version "4.0.0"
```

---

## Licença

Distribuído sob a **Licença de Uso Livre Não-Comercial** descrita em [LICENSE.md](LICENSE.md):

- **Sempre livre e gratuito** para uso pessoal, educacional, acadêmico e sem fins lucrativos (incluindo estudo, modificação e compartilhamento sob os mesmos termos).
- **Uso comercial somente mediante autorização expressa por escrito** do mantenedor (**Jorge Braga**).
- Fornecido **"no estado em que se encontra" (AS IS)** — recomenda-se manter backups antes de renomear grandes volumes de arquivos.
