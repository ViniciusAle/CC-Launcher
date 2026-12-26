# CC-Launcher

Launcher do Cobble Crashers para Windows. Uma janela própria instala os mods na versão certa e abre o jogo já entrando no servidor. O login Microsoft, o Java e o NeoForge ficam com o Prism Launcher 12, usado por baixo e sem alterações.

## Montar

1. Ponha o pacote de mods (`.mrpack`) em `pacotes/`.
2. Rode `powershell -ExecutionPolicy Bypass -File testar.ps1`
3. Rode `powershell -ExecutionPolicy Bypass -File montar.ps1 -Zip`

Saem a pasta `dist/CobbleCrashers` e o `dist/CobbleCrashers.zip`, que é o arquivo para os jogadores.

**Nunca mande uma pasta que já foi aberta:** o login fica em `prism/accounts.json` e os mods de terceiros ficam na instância. Para testar, use uma cópia. A montagem se recusa a apagar uma pasta que já tenha conta dentro.

## Atualizar o ccclient

O `ccclient` do pacote precisa ser da mesma versão do servidor. Gere outro `.mrpack` com o jar novo em `overrides/mods/`, monte de novo e mande o zip. Quem já usa pode trocar só o `arquivos/pacote.mrpack`: o launcher retira o jar antigo no próximo Jogar. Ainda não existe atualização pela internet.

## Como funciona

- `src/Pacote.cs`: lê o `.mrpack`, baixa os mods só de `cdn.modrinth.com`, confere cada um por SHA-512 e conserta o que estiver diferente. Não mexe nas opções nem nos mods que o jogador adicionou.
- `src/Launcher.cs` e `src/Janela.xaml`: a janela.
- `prism/`: tema, fundo, ajustes e a instância do servidor (versões do Minecraft e do NeoForge, endereço).
- `arte/`: logo, fundo e fontes. As fontes são OFL, com a licença ao lado.
- `testes/`: testes da instalação.

Mods de terceiros não vão no zip nem no git; cada jogador baixa do Modrinth.

## Avisos

Não é um produto oficial do Minecraft. Não aprovado pela Mojang ou Microsoft, nem associado a elas. O Prism Launcher é um projeto independente (GPL-3.0) e não apoia este launcher.
