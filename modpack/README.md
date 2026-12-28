# Pasta de atualizações do Modpack

Esta pasta é consultada diretamente pelo **Cobble Crashers Launcher** quando o jogador clica em **Atualizar** (ou na primeira abertura).

## Como publicar uma nova versão do modpack

1. Exporte o `.mrpack` novo no Prism/Freesm/Modrinth (com o número de versão atualizado).
2. Rode na raiz do repositório:
   ```powershell
   powershell -ExecutionPolicy Bypass -File atualizar-modpack.ps1 -Arquivo "C:\caminho\do\novo.mrpack"
   ```
   O script remove automaticamente arquivos pessoais (`saves/`, `screenshots/`, `debug/`, `.mixin.out/`, `xaero/`), salva o pacote limpo em `modpack/CobbleCrashers.mrpack` e atualiza `modpack/versao.json` com a versão e o `SHA-256`.
3. Faça **commit e push** para a branch `main`.
4. Na próxima vez que os jogadores abrirem o launcher ou clicarem em **Atualizar**, o modpack será atualizado automaticamente sem precisar baixar um instalador novo!
