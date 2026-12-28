# Cobble Crashers Launcher (Base Freesm)

Launcher simples para Windows do servidor **Cobble Crashers** com identidade visual cósmica/arcana (astrolábio dourado e fenda ciano/magenta), usando o **Freesm Launcher 3.1.0** portátil por baixo e configurado por padrão com o único modpack **Cobble Crashers** (`Minecraft 1.21.1` + `NeoForge 21.1.268`).

## O que vem pronto

- **Janela única minimalista (WPF)**: tela focada no botão **JOGAR**, com campo de **Nick offline** integrado (cria/usa conta Offline V3 direto no `accounts.json` do Freesm sem apagar contas Microsoft/Ely.by) e botão **Contas e opções** para gerenciar contas e memória no Freesm.
- **Modpack padrão embutido**: sincroniza automaticamente os mods, configs, resourcepacks (`cobblecrashers`), `cobblemon/`, `showdown/`, `options.txt` e `servers.dat` (com o servidor Cobble Crashers) a partir de `pacotes/Cobble Crashers.zip` (ou `.mrpack`), descartando arquivos pessoais/cache (`saves/`, `screenshots/`, `xaero/`, `.mixin.out/`).
- **Tema nativo combinando no Freesm**: `freesm/themes/cobblecrashers/` e `freesm/catpacks/cobblecrashers/` aplicam o mesmo visual espacial/dourado/ciano/magenta dentro do Freesm Launcher.

## Como montar / atualizar o modpack

1. Substitua `pacotes/Cobble Crashers.zip` (ou coloque um `.mrpack` em `pacotes/`).
2. Rode os testes:
   ```powershell
   powershell -ExecutionPolicy Bypass -File testar.ps1
   ```
3. Monte o launcher e o instalador:
   ```powershell
   powershell -ExecutionPolicy Bypass -File montar.ps1
   ```
   Saídas geradas em `dist/`:
   - `dist/CobbleCrashers/Cobble Crashers.exe` (versão portátil pronta para rodar)
   - `dist/Instalar Cobble Crashers.exe` (instalador único para distribuir aos jogadores)
