# Guia de Organização Visual — Cobble Crashers Launcher

Este documento descreve **exatamente como o Cobble Crashers Launcher está estruturado visualmente**, com medidas em pixels, camadas, estados interativos, especificações de imagem/vídeo e lista de assets para que o designer possa criar ou redesenhar todo o visual do launcher com 100% de fidelidade.

---

## 1. Dimensões Gerais e Tecnologia da Janela

- **Tecnologia de interface:** WPF (`.NET Framework 4.7.2` / XAML) — suporta imagens PNG/JPG, vetores SVG (`Path`), gradientes, sombras, transparência, fontes customizadas (`.ttf`/`.otf` embutidas) e **vídeo em loop (`MP4`)**.
- **Tamanho da janela principal:** **`1080 × 620 px`** (tamanho fixo, sem bordas padrão do Windows — toda a moldura e os botões `–` / `×` são customizados).
- **Moldura externa atual:** `2 px` dourada (`#E6BA57`) com contorno externo escuro (`#26180B`, `1.5 px`) e raio `6 px`.
- **Área útil interna:** **`1074 × 614 px`**, dividida em **2 colunas**:
  - **Coluna Esquerda (Barra Lateral / HUD):** `244 × 614 px`
  - **Coluna Direita (Banner + HUD Inferior):** `830 × 614 px`
    - **Topo Direito (Área Principal — Imagem ou Vídeo):** `830 × 492 px`
    - **Base Direita (HUD Inferior):** `830 × 122 px`

---

## 2. Mapa Estrutural do Layout (1080 × 620 px)

```text
┌───────────────────┬──────────────────────────────────────────────────────────┐
│  LATERAL (244px)  │              ÁREA PRINCIPAL (830 × 492 px)               │
│                   │             [Imagem .jpg OU Vídeo .mp4 do Git]     [-][x]│
│  [COBBLE CRASHERS]│                                                          │
│  1.21.1 • NEOFORGE│                                                          │
│ ───────────────── │                                                          │
│  REDES DO SERVIDOR│                                                          │
│  [ Discord     ↗ ]│                                                          │
│  [ Instagram   ↗ ]│                    (Área livre para arte                 │
│                   │                     ou vídeo animado)                    │
│  ÚLTIMO VÍDEO YT  │                                                          │
│  ┌───────────────┐│                                                          │
│  │  Thumbnail    ││                                                          │
│  │  16:9  [▶]    ││                                                          │
│  │  Título 2 lin.││  Texto de status (ex: Pronto para jogar...)              │
│  │  @Cobble... ↗ ││  ══════════════════════════════════════════════════════  │
│  └───────────────┘│                      ┌──────────────┐                    │
│ ───────────────── ├──────────────────────┤    JOGAR     ├────────────────────┤
│  NICK NO JOGO     │  [✓] Versão Leve     │  (ou ENCERRAR)│  RAM   [-] 6GB [+]│
│  [ Leonardo     ] │  Desativa o Punchy   └──────────────┘  [Contas] [Pasta]  │
│  ┌───────────────┐│                      [Compartilhar log*]                 │
│  │Cobble v1.0.0  ││  NÃO É UM PRODUTO OFICIAL DO MINECRAFT...                │
│  │↻ Atualizar    ││                  HUD INFERIOR (830 × 122 px)             │
└──┴───────────────┴┴──────────────────────────────────────────────────────────┘
* O botão "Compartilhar log" aparece somente quando o jogo está rodando (modo ENCERRAR).
```

---

## 3. Detalhamento de Cada Área e Medidas Exatas

### A. Barra Lateral Esquerda (`244 × 614 px`)
Padding interno: `14 px` nas laterais, `16 px` no topo, `14 px` na base (**largura útil dos elementos: `216 px`**). Possui ornamentos nos 4 cantos (`13 × 13 px`).

| Ordem | Componente | Dimensão | Comportamento / Conteúdo |
| :--- | :--- | :--- | :--- |
| **1** | **Logo / Nome do Servidor** | `188 × até 74 px` | Imagem `arte/titulo.png` centralizada (somente o wordmark, sem ícone ao lado) + subtítulo `1.21.1 • NEOFORGE` logo abaixo. |
| **2** | **Redes do Servidor** | `216 × 36 px` (cada) | 2 botões empilhados com `6 px` de espaço: **Discord** (ícone + texto + `↗`) e **Instagram** (ícone + texto + `↗`). |
| **3** | **Card Último Vídeo YouTube** | `216 × ~182 px` | Buscado automaticamente via RSS do canal `@CobbleCrashers`: miniatura `16:9` (`~200 × 110 px`) com ícone `▶` centralizado + título (máx. 2 linhas com reticências) + rodapé `@CobbleCrashers • Assistir ↗`. Clicar abre o vídeo no navegador. |
| **4** | **Campo de Nick / Conta** | `216 × 38 px` | Rótulo `NICK NO JOGO` acima + campo editável (até 16 caracteres) para jogar offline. **Quando o jogador faz login em conta oficial (Microsoft / Ely.by):** o rótulo muda para `CONTA OFICIAL (MICROSOFT)`, exibe o nick logado + cadeado `🔒` à direita e o campo fica **bloqueado/não clicável**. |
| **5** | **Botão Versão / Atualização** | `216 × 46 px` | Linha 1: versão instalada (ex.: `Cobble Crashers v1.0.0`). Linha 2: `↻ Verificar atualização` — muda automaticamente para `⬇ Atualizar para vX.Y.Z` (em destaque ciano) quando há atualização no GitHub. |

---

### B. Área Principal de Destaque (`830 × 492 px`) — **Aceita Imagem OU Vídeo**
Esta área é **100% dinâmica via GitHub** (pasta `arte/` do repositório). Sempre que o jogador abre o launcher, ele verifica automaticamente se há uma nova arte/vídeo publicada e atualiza em cache local sem precisar reinstalar o launcher.

- **Encaixe automático:** `Stretch="UniformToFill"` centralizado (`AlignmentX="Center"`, `AlignmentY="Center"`). Nunca distorce a imagem/vídeo e nunca deixa faixas pretas.
- **Proporção exata da área:** **`830 × 492 px` (~16:9,5)**. Artes em **`1660 × 984 px`** (2× exato) ou **`1920 × 1080 px`** (16:9 padrão) encaixam perfeitamente (em 16:9 o corte lateral é menor que 3%).
- **Sobreposições (Zonas Seguras — evite textos importantes nesses locais):**
  - **Canto superior direito (`95 × 50 px`):** botões flutuantes Minimizar (`–`) e Fechar (`×`), cada um `36 × 34 px` com margem `14 px` da borda.
  - **Base do banner (últimos `~58 px` de altura):**
    - Degradê escuro sutil na base para garantir leitura;
    - Texto de status (ex.: `Pronto para jogar Cobble Crashers.`, `Baixando modpack 45%…`);
    - Barra de progresso horizontal (`8 px` de altura, largura total com margem `20 px`);
    - Centro inferior: os **`24 px` superiores do botão JOGAR** invadem levemente a base do banner (estilo Minecraft Launcher).

#### Regras de Vídeo vs. Imagem no GitHub
| Tipo | Arquivo no GitHub | Especificações Recomendadas |
| :--- | :--- | :--- |
| **Vídeo (prioridade)** | `arte/banner.mp4` | **MP4 (codec H.264, `yuv420p`)**, sem áudio (toca sempre mudo em loop infinito), `30 fps`, resolução `1660 × 984` ou `1920 × 1080`, duração de `5 a 15 s` com loop contínuo, peso ideal **até 15 MB** (limite máximo: 60 MB). *O vídeo pausa automaticamente quando o jogo abre ou o launcher minimiza (0% de impacto no FPS).* |
| **Imagem (estática ou capa do vídeo)** | `arte/banner.jpg` | **JPG ou PNG** (salvo com o nome `banner.jpg`), `1660 × 984` ou `1920 × 1080`. Se `banner.mp4` existir no GitHub, `banner.jpg` funciona como capa instantânea/fallback; se `banner.mp4` for removido do GitHub, o launcher volta automaticamente para `banner.jpg`. |

---

### C. HUD Inferior (`830 × 122 px`)
Dividido em 3 zonas horizontais (Esquerda | Centro | Direita), com moldura dourada superior (`2 px`) e ornamentos nos 4 cantos (`13 × 13 px`).

| Zona | Componente | Dimensão | Descrição |
| :--- | :--- | :--- | :--- |
| **Esquerda** | **Versão Leve** | `~148 × 42 px` + legenda | Checkbox estilo pílula (`Versão Leve`) + texto auxiliar `Desativa o mod Punchy` logo abaixo. Margem esquerda `22 px`. |
| **Centro (Topo)** | **JOGAR / ENCERRAR** | **`262 × 74 px`** | Centralizado horizontalmente, **sobreposto `24 px` para cima** na borda do banner. Dourado no modo `JOGAR`; vermelho carmesim no modo `ENCERRAR` (quando o Minecraft está rodando). |
| **Centro (Abaixo)** | **Compartilhar log** | **`212 × 34 px`** | **Oculto** quando o jogo está fechado; aparece `8 px` abaixo do botão `ENCERRAR` enquanto o jogo estiver rodando. Envia a log sanitizada para `mclo.gs`, abre no navegador e copia o link. |
| **Direita (Topo)** | **Memória RAM** | **`208 × 38 px`** | Rótulo `RAM` à esquerda + seletor `[-]  6 GB  [+]` à direita (botões quadrados `26 × 26 px`). Margem direita `22 px`. |
| **Direita (Base)** | **Contas** e **Pasta** | **`208 × 38 px`** (total) | Dois botões lado a lado (`~100 × 38 px` cada, `7 px` de espaçamento), alinhados na mesma largura do seletor de RAM: `👤 Contas` (abre somente a janela de Contas) e `📁 Pasta` (abre a pasta `minecraft/`). |
| **Rodapé** | **Aviso legal** | `FontSize 9.5` | Texto discreto alinhado à base esquerda (`NÃO É UM PRODUTO OFICIAL DO MINECRAFT. Baseado no Freesm Launcher (GPL-3.0).`). |

---

## 4. Todos os Assets e Telas Auxiliares

| Arquivo no Projeto | Formato / Resolução | Onde é usado |
| :--- | :--- | :--- |
| `arte/logo.png` | PNG `256 × 256` (ou `64 × 64` pixel-art) | **Todos os ícones do app:** executável `.exe`, barra de tarefas, atalhos da Área de Trabalho/Menu Iniciar, instalador, ícone da instância no Freesm e janela de Contas (`icone.ico` é gerado automaticamente em `256/64/48/32/16`). |
| `arte/titulo.png` | PNG transparente (`~770 × 330`, proporção ~2,3:1) | Wordmark principal **COBBLE CRASHERS** no canto superior esquerdo do launcher e do instalador. |
| `arte/banner.jpg` | JPG/PNG (`1660 × 984` ou `1920 × 1080`) | Banner estático (ou capa/fallback do vídeo) buscado automaticamente do GitHub. |
| `arte/banner.mp4` | MP4 H.264 mudo (`1660 × 984` ou `1920 × 1080`) | *(Opcional)* Banner em vídeo animado buscado automaticamente do GitHub. |
| `src/Estilos.xaml` + `src/Janela.xaml` | XAML (WPF) | Definição completa de cores, bordas, cantos, botões, fontes e animações de hover/clique do launcher. |
| `src/Instalador.xaml` | Janela `820 × 520 px` | Tela do instalador WPF fallback (o instalador principal do GitHub Releases usa Inno Setup 6 com `build/icone.ico`). |
| `freesm/themes/cobblecrashers/` | `theme.json` + `themeStyle.css` | Tema escuro da janela de **Contas** (`Configurações - CobbleCrashers`). |

---

## 5. Paleta de Cores e Tipografia Atuais (Referência)

| Elemento | Cores Atuais (Hex) |
| :--- | :--- |
| **Fundo dos painéis HUD (lateral e inferior)** | Degradê `#362D57` → `#2F274D` → `#282143` |
| **Moldura externa e divisórias douradas** | `#E6BA57` (ouro), `#7B4E19` (sombra bronze), `#26180B` (contorno escuro) |
| **Botões padrão (Redes, Versão, Contas, Pasta, Leve)** | Degradê `#564C7D` → `#453C69`, borda `#9C92C2`, hover borda `#F2C864` |
| **Campo de Nick (editável / bloqueado oficial)** | Editável: fundo `#211B38`, borda `#8E84B5` · Oficial: fundo `#1E2040`, borda `#69D9FF`, texto `#BCEFFF` |
| **Botão JOGAR** | Degradê `#FCE081` → `#F0BE4C` → `#DF9E2C`, texto `#4E2D0B`, contorno `#2B1908` |
| **Botão ENCERRAR** | Degradê `#E64268` → `#C4254D` → `#961838`, texto `#FFF4F6`, contorno `#2B0914` |
| **Barra de progresso** | Trilho `#20183A`, preenchimento `#A83A7E` → `#DF6C7D` → `#F6D57C` |
| **Textos** | Principal `#F6F2FF`, rótulos `#C0B7DF`, destaque ciano `#74DCFF`, destaque ouro `#FBE399` |
| **Fontes atuais** | `Segoe UI Variable Text` / `Segoe UI` (interface) e `Trebuchet MS` ExtraBold (`JOGAR`/`ENCERRAR`). *Podemos embutir qualquer fonte `.ttf`/`.otf` enviada pelo designer!* |

---

## 6. Estados Interativos para o Designer Considerar

Se o designer for desenhar o mockup completo (Figma / Photoshop / Aseprite), o ideal é prever estes **5 estados**:
1. **Tela padrão (pronto para jogar):** botão `JOGAR` ativo, campo de nick editável, `Versão Leve` marcado/desmarcado.
2. **Hover e Clique:** realce ao passar o mouse nos botões (redes, versão, RAM, Contas, Pasta, JOGAR/ENCERRAR).
3. **Jogo rodando:** botão central vira `ENCERRAR`, botão `Compartilhar log` aparece logo abaixo dele, campos de Nick/RAM/Versão Leve ficam desabilitados (`Opacity 0.5`).
4. **Conta oficial logada:** campo de Nick fica travado com destaque visual (cadeado + rótulo `CONTA OFICIAL (MICROSOFT)`).
5. **Atualização disponível / Baixando:** botão de versão destaca `⬇ Atualizar para vX.Y.Z` e a barra de progresso na base do banner preenche de `0%` a `100%`.

---

## 7. Checklist do que o Designer Pode Entregar

Para aplicarmos o visual final no launcher com fidelidade total:
- [ ] **Mockup da tela inteira (`1080 × 620 px`)** no estado padrão e no estado rodando (`ENCERRAR` + `Compartilhar log`);
- [ ] **Fontes customizadas** (arquivos `.ttf` ou `.otf`, se houver);
- [ ] **Assets recortados (PNG transparente ou SVG):**
  - Molduras / ornamentos especiais ou texturas de fundo de botão (se usar pixel art ou texturas que não sejam só gradiente);
  - Ícones customizados (Discord, Instagram, Contas, Pasta, Cadeado, Compartilhar log, Pokébolas/emblemas do `JOGAR`, ícone `CC` em `256 × 256` e wordmark `COBBLE CRASHERS`);
- [ ] **Banner inicial:** `banner.jpg` (`1660 × 984` ou `1920 × 1080`) e, se quiser banner animado, `banner.mp4` (H.264, `30 fps`, loop mudo).
