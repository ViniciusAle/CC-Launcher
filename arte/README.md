# Arte e Banner Dinâmico do Cobble Crashers (Imagem ou Vídeo)

O launcher busca automaticamente o destaque principal (área grande de `830 × 492 px`) direto deste repositório no GitHub, aceitando **vídeo em loop** ou **imagem**:

## 1. Para usar VÍDEO em loop (prioridade automática)
- **Arquivo:** `arte/banner.mp4`
- **URL usada pelo launcher:** `https://raw.githubusercontent.com/ViniciusAle/CC-Launcher/main/arte/banner.mp4`
- **Especificações recomendadas:**
  - Formato: **MP4 (H.264 / `yuv420p`)** — sem áudio (o launcher sempre toca mudo e pausa automaticamente quando o jogo abre ou a janela minimiza, sem consumir FPS).
  - Resolução: `1920 × 1080` ou `1660 × 984`, `30 fps`, loop suave de `5 a 15 segundos`.
  - Tamanho ideal: até **15 MB** (limite técnico de segurança: 60 MB).
- Sempre mantenha `arte/banner.jpg` no repositório também: ele serve de capa instantânea enquanto o vídeo carrega e de fallback caso o PC não tenha codec H.264.

## 2. Para usar IMAGEM estática
- **Arquivo:** `arte/banner.jpg`
- **URL usada pelo launcher:** `https://raw.githubusercontent.com/ViniciusAle/CC-Launcher/main/arte/banner.jpg`
- **Tamanho recomendado:** `1660 × 984` ou `1920 × 1080` (JPG ou PNG salvo com o nome `banner.jpg`).
- Se existir um `arte/banner.mp4` antigo no repositório, basta apagá-lo que todos os launchers voltam automaticamente para `arte/banner.jpg`.

## Como trocar para todos os jogadores
1. Envie o novo `arte/banner.mp4` (para vídeo) ou substitua `arte/banner.jpg` (para imagem) direto pela interface web do GitHub dentro da pasta `arte/`.
2. Na próxima abertura do launcher (ou ao clicar no botão de atualização), o launcher detecta automaticamente a mudança via `ETag` e atualiza sem precisar reinstalar nada.
