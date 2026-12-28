# Cobble Crashers Launcher (Base Freesm)

Launcher simples para Windows do servidor **Cobble Crashers** com identidade visual cósmica/arcana, usando o **Freesm Launcher 3.1.0** portátil por baixo e configurado com o único modpack **Cobble Crashers** (`Minecraft 1.21.1` + `NeoForge 21.1.268`).

## Recursos principais

- **Instalador leve (~25 MB) + Java 21 automático**: verifica se o Java 21 já está instalado no computador e, se faltar, baixa e instala automaticamente.
- **Atualizações do modpack direto do GitHub**: o botão **↻ Verificar atualização** compara `modpack/versao.json` com a versão instalada e baixa automaticamente `modpack/CobbleCrashers.mrpack` (com conferência `SHA-256`) quando houver novidade.
- **Tela única minimalista (WPF)**: visual do modpack, seletor direto de **Memória RAM** (em GB, com limite seguro automático), opção **Versão Leve** (desativa o mod **Punchy** listado em `light.txt`), campo opcional de **Nick offline** (ou conta Microsoft/Ely.by em **Contas e configurações**) e botão inteligente **JOGAR / ENCERRAR** (detecta se o jogo está aberto e permite forçar o fechamento caso trave).
- **Confiabilidade e redução de falsos positivos em antivírus**:
  - Usa apenas APIs públicas documentadas do Windows (`kernel32.dll`, sem `ntdll.dll` nem `WScript.Shell`), manifesto Win32 (`asInvoker`) e metadados completos no executável.
  - Instalador gerado com **Inno Setup 6** ([instalador.iss](instalador.iss)) e build público transparente via **GitHub Actions** ([.github/workflows/build.yml](.github/workflows/build.yml)) com `SHA256SUMS.txt`.

## Como atualizar o modpack para os jogadores (sem gerar instalador novo)

1. Exporte o novo `.mrpack` e rode:
   ```powershell
   powershell -ExecutionPolicy Bypass -File atualizar-modpack.ps1 -Arquivo "C:\caminho\do\novo.mrpack"
   ```
   Isso limpa arquivos pessoais/cache, atualiza `modpack/CobbleCrashers.mrpack` e gera o novo `modpack/versao.json` com o `SHA-256`.
2. Faça `git add modpack/ && git commit && git push`.
3. Todos os jogadores recebem o aviso de nova versão ao abrir o launcher ou clicando em **↻ Verificar atualização**.

## Como montar o instalador

- **Automático no GitHub:** a cada push na `main` (ou tag `v*`), o GitHub Actions compila o instalador com **Inno Setup 6** e disponibiliza `Instalar Cobble Crashers.exe` + `SHA256SUMS.txt` em **Actions → Artifacts** (ou **Releases** ao criar uma tag `v1.1.0`).
- **Localmente no Windows:**
  ```powershell
  powershell -ExecutionPolicy Bypass -File testar.ps1
  powershell -ExecutionPolicy Bypass -File montar.ps1
  ```
  *(Dica: após gerar a versão final, submeta `Instalar Cobble Crashers.exe` gratuitamente em [Microsoft Security Intelligence](https://www.microsoft.com/en-us/wdsi/filesubmission) como "Software developer → Incorrectly detected" para limpar alertas do Windows Defender.)*
