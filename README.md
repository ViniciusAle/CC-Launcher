# Cobble Crashers Launcher (Base Freesm)

Launcher simples para Windows do servidor **Cobble Crashers** com identidade visual cósmica/arcana (astrolábio dourado e fenda ciano/magenta), usando o **Freesm Launcher 3.1.0** portátil por baixo e configurado por padrão com o único modpack **Cobble Crashers** (`Minecraft 1.21.1` + `NeoForge 21.1.268`).

## Recursos principais

- **Instalador 1-clique para leigos (`Instalar Cobble Crashers.exe`)**: instala sem precisar de administrador, cria os atalhos, **verifica automaticamente se o Java 21 já existe na máquina e, se não existir, baixa e instala automaticamente**.
- **Tela única minimalista (WPF)**: visual do modpack, seletor direto de **Memória RAM** (em GB, com limite seguro automático), opção **Versão Leve** (desativa o mod **Punchy** listado em `light.txt`), campo opcional de **Nick offline** (ou conta Microsoft/Ely.by em **Contas e configurações**) e botão inteligente **JOGAR / ENCERRAR** (detecta se o jogo está aberto e permite forçar o fechamento caso trave).
- **Modpack único integrado**: aceita `.mrpack` (como `Cobble Crashers BETA.mrpack`) ou `.zip` de instância Prism/Freesm em `pacotes/`, filtrando arquivos pessoais/cache (`saves/`, `screenshots/`, `.mixin.out/`, `debug/`) e validando downloads do Modrinth por SHA-512.
- **Tema nativo combinando no Freesm**: `freesm/themes/cobblecrashers/` e `freesm/catpacks/cobblecrashers/` mantêm a mesma identidade visual dentro do Freesm Launcher.

## Como montar / atualizar o modpack

1. Coloque o `.mrpack` mais recente em `pacotes/` (ex.: `Cobble Crashers BETA.mrpack`).
2. Rode os testes:
   ```powershell
   powershell -ExecutionPolicy Bypass -File testar.ps1
   ```
3. Monte o launcher e o instalador:
   ```powershell
   powershell -ExecutionPolicy Bypass -File montar.ps1
   ```
   Saídas em `dist/`:
   - `dist/Instalar Cobble Crashers.exe` (instalador único para os jogadores)
   - `dist/CobbleCrashers/Cobble Crashers.exe` (versão portátil)
