# Supla - Papito em São Paulo

Uma aventura 2D com ação, música e a energia das ruas de São Paulo.

Acompanhe Papito e sua banda em uma jornada pela cidade rumo ao palco. Explore os cenários, converse com personagens, ajude a equipe e enfrente os obstáculos que aparecem pelo caminho. Entre equipamentos, ensaios e muita correria, cada missão aproxima a banda do próximo show.

## O jogo

- **Ação com visão de cima:** movimente-se, mire com o mouse e combine ataques, esquivas e um pulso especial.
- **Exploração e missões:** interaja com personagens, transporte equipamentos e resolva desafios pelo cenário.
- **Música na aventura:** participe de momentos de ritmo e acompanhe a trilha e os efeitos integrados ao jogo.
- **Visual retrô:** cenários e personagens em 2D, com uma identidade inspirada na cultura urbana e no rock.
- **Progresso local:** continue sua jornada e acompanhe pontuações, conquistas e desempenho.
- **Opções de jogo:** ajuste a dificuldade, os volumes de música e efeitos e a redução de movimento.

## Gameplay

Sequências de demonstração encenadas no motor do jogo, em loop e sem áudio.

### Explore São Paulo

Um passeio pelo MASP, pela Galeria do Rock e pelo Bixiga.

![Tour pelos cenários de São Paulo](docs/images/gameplay/opcao-1-tour.gif)

### Ação, esquiva e pulso

Combate musical nas ruas de Santa Ifigênia.

![Combate com ataques, esquiva e pulso](docs/images/gameplay/opcao-2-acao.gif)

### Missões e ritmo

Entrega de equipamento e um trecho do desafio de ritmo.

![Entrega de equipamento e desafio de ritmo](docs/images/gameplay/opcao-3-missao-e-ritmo.gif)

## Galeria de mapas

Capturas dos cenários geradas pelo renderizador do jogo.

<table>
  <tr>
    <td width="50%"><strong>MASP</strong><br><img src="docs/images/mapas/masp.png" alt="Cenário do MASP" width="640"></td>
    <td width="50%"><strong>Galeria do Rock</strong><br><img src="docs/images/mapas/galeria-do-rock.png" alt="Cenário da Galeria do Rock" width="640"></td>
  </tr>
  <tr>
    <td><strong>Estação República</strong><br><img src="docs/images/mapas/estacao-republica.png" alt="Cenário da Estação República" width="640"></td>
    <td><strong>Santa Ifigênia</strong><br><img src="docs/images/mapas/santa-ifigenia.png" alt="Cenário de Santa Ifigênia" width="640"></td>
  </tr>
  <tr>
    <td><strong>Hangar 110 / Bom Retiro</strong><br><img src="docs/images/mapas/hangar-110.png" alt="Cenário do Hangar 110" width="640"></td>
    <td><strong>Ensaio no Bixiga</strong><br><img src="docs/images/mapas/ensaio-no-bixiga.png" alt="Cenário do ensaio no Bixiga" width="640"></td>
  </tr>
  <tr>
    <td><strong>Vale do Anhangabaú</strong><br><img src="docs/images/mapas/vale-do-anhangabau.png" alt="Cenário do Vale do Anhangabaú" width="640"></td>
    <td><strong>Concreto e Distorção</strong><br><img src="docs/images/mapas/concreto-e-distorcao.png" alt="Cenário de Concreto e Distorção" width="640"></td>
  </tr>
</table>

## Como jogar

### Requisitos

- Windows com **Windows PowerShell 5.1** (`powershell.exe`) e .NET Framework.
- Teclado e mouse.

### Iniciar

1. Use **Code → Download ZIP** para baixar o repositório.
2. Extraia o ZIP para uma pasta.
3. Abra a pasta extraída e dê dois cliques em **`INICIAR.cmd`**.
4. No menu do jogo, pressione **Enter** para começar.

Mantenha os arquivos e as pastas do projeto juntos. O jogo deve ser iniciado a partir da pasta extraída, e não de dentro do ZIP.

Se preferir iniciar pelo terminal, abra o Windows PowerShell na pasta do jogo e execute:

```powershell
powershell.exe -NoLogo -NoProfile -STA -File .\Supla_Papito_SP.ps1
```

O iniciador usa o Windows PowerShell clássico; o PowerShell 7 não é compatível com esta versão.

## Controles

| Ação | Comando |
| --- | --- |
| Mover | **W, A, S, D** ou **setas** |
| Mirar | **Mouse** |
| Atacar | **Botão esquerdo do mouse** |
| Interagir | **F** ou **E** |
| Esquivar | **Espaço** |
| Pulso especial | **R** |
| Soltar equipamento carregado | **G** |
| Diário de missões | **J** ou **Q** |
| Bestiário | **B** |
| Pausar | **P** ou **Esc** durante a partida |
| Confirmar e avançar | **Enter** |
| Tela cheia | **F11** ou **Alt + Enter** |
| Ligar ou desligar efeitos sonoros | **M** |

Nos desafios de ritmo, use **F**, **E** ou **Espaço**, seguindo as indicações na tela. Algumas interações exigem manter a tecla pressionada.

## Progresso

O progresso e as preferências ficam salvos localmente. O jogo procura o salvamento ao iniciar e registra o avanço durante a aventura.

## Arquivos do projeto

```text
INICIAR.cmd          Iniciador para Windows
Supla_Papito_SP.ps1   Jogo com código integrado
src/                 Código-fonte em C#
tests/               Testes automatizados
```

Projeto independente de fã, inspirado no rock e na cidade de São Paulo.
