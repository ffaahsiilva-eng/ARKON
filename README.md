# Hades-Style Isometric Action Roguelike

Um jogo de ação roguelike isométrico desenvolvido na **Unity 6** utilizando a **Universal Render Pipeline (URP)**, com visual estilizado em cartoon/comic e combate ágil inspirado em Hades.

---

## 🎮 Controles

| Ação | Teclas | Descrição |
|---|---|---|
| **Mover** | `W`, `A`, `S`, `D` | Movimentação fluida com física e animação de corrida |
| **Mirar** | `Cursor do Mouse` | Rotação e alinhamento do ataque em direção ao cursor |
| **Corte de Espada (Básico)** | `Botão Esquerdo` / `J` / `Z` | Golpe de corte em arco com efeito visual de lâmina (*slash arc*) |
| **Ataque Longo (Especial)** | `Botão Direito` / `Q` / `K` / `X` | Estocada com impulso para a frente e disparo de onda cortante perfurante |
| **Dash / Slide** | `Espaço` / `Shift` | Esquiva rápida com rastro luminoso (*trail*) e invulnerabilidade momentânea |

---

## ✨ Principais Características

- **Visual Cartoon Estilizado (URP)**:
  - Shader customizado de alto desempenho (*single-pass comic toon*) com contornos dinâmicos, rampa de sombras vibrante e correção de saturação.
  - Iluminação atmosférica com tochas cintilantes, poças de ácido reagentes e círculo mágico luminoso.
- **Heroína Animada**:
  - Modelo 3D com rig Humanoid e conjunto de animações completas: *Idle de combate*, *Corrida com espada*, *Dash Slide*, *Corte*, *Estocada* e *Morte*.
- **Sistema de Efeitos Visuais (VFX)**:
  - Sistema de flipbook animado de alta performance (`FlipbookVfxInstance`) usando `MaterialPropertyBlock` sem alocação de memória no ciclo de renderização.
  - Onda cortante perfurante de energia para o Ataque Longo.
  - Efeito de corte cartoon em arco frontal.
  - Nuvem de fumaça em formato de caveira cartoon ao derrotar monstros.
- **Inimigos e Spawner**:
  - Hordas de zumbis animados que perseguem o jogador, atacam em alcance próximo e reagem com flashes de impacto e números de dano flutuantes (*Damage Numbers*).

---

## 🛠️ Tecnologias Utilizadas

- **Engine**: Unity 6 (6000.6.11f1)
- **Render Pipeline**: Universal Render Pipeline (URP)
- **Input**: Novo Unity Input System
- **Linguagem**: C# (.NET Standard 2.1)

---

## 🚀 Como Executar o Projeto

1. Clone este repositório:
   ```bash
   git clone https://github.com/<SEU_USUARIO>/<REPOSITORIO>.git
   ```
2. Abra o **Unity Hub** e clique em **Add > Add project from disk**.
3. Selecione a pasta raiz deste repositório.
4. Abra o projeto na versão **Unity 6**.
5. No painel *Project*, navegue até `Assets/_Game/Scenes/` e abra a cena **`HadesStyle.unity`**.
6. Clique no botão **Play** no topo do editor para jogar!
