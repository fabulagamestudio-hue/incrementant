# Fornos, bigornas, estações da cozinha, camas do hospital e postos das salas antigas

Arte das estruturas da fundição e da forja (REQ-114, etapa 5 do [documento 51](../../../../Docs/01_Design/51_Fundidora_ferreira_fornos_e_bigornas.md)), das estações da cozinha (REQ-118) das camas do hospital (REQ-145, [HospitalGuide](../../Scripts/Runtime/Colony/HospitalGuide.md)) e dos postos das salas antigas (REQ-197: berço, carteira e baia do [documento 53](../../../../Docs/01_Design/53_Postos_de_trabalho_bercario_escola_e_fazenda.md)). Como o jogo usa: [WorkshopGuide](../../Scripts/Runtime/Colony/WorkshopGuide.md), "Desenho dos fornos e das bigornas", e [KitchenGuide](../../Scripts/Runtime/Colony/KitchenGuide.md), "Arte". Prévia ampliada: [Postos_bercario_escola_fazenda_2026-12-12.png](../../../../Docs/02_World_Art_UI/Postos_bercario_escola_fazenda_2026-12-12.png) (a folha inteira; as de 2026-12-07 e antes não têm os postos das salas antigas).

| Arquivo | Conteúdo |
|---|---|
| `WorkshopStructures.png` | 384 × 48 RGBA, 8 texels por célula, só a [paleta mestra](../Palette/README.md). Atribuído em **Sheet** do `WorkshopView` (cena AntFarm). Importação: sRGB, Point, Clamp, sem compressão, sem mipmaps |
| `Source~/workshop_structures.py` | Gerador do PNG e da prévia (a pasta com `~` não é importada) |

## Como refazer

```bash
python -I "Assets/Project/Art/Workshop/Source~/workshop_structures.py" Assets/Project/Art/Palette/MasterPalette.hex Assets/Project/Art/Workshop/WorkshopStructures.png Docs/02_World_Art_UI/Postos_bercario_escola_fazenda_2026-12-12.png
```

Precisa de Python com `numpy` e `Pillow`. O desenho é feito direto em 8x8 (não passa pelo `halve_pixel_art.py`).

## Folha

A ordem e as medidas são as constantes do `WorkshopView`: mudar um lado pede mudar o outro. Linha 0 da imagem em cima.

| Faixa | Quadros |
|---|---|
| y 0–15 (piso, 24 × 16, frente em cima) | forno vazio, forno com serapilheira, forno aceso 1 e 2, bigorna de cobre, de ferro e de ouro, contorno do lugar em obra; estação da cozinha vazia, carregada, cozinhando 1 e 2; cama do hospital (12); berço (13), carteira (14) e baia (15) |
| y 16–39 (parede da esquerda, 16 × 24, frente à direita) | os 8 primeiros quadros (a estação só fica solta na sala); a parede da direita é espelhada no jogo |
| y 40–47 (8 × 8) | ícones de pedra, areia, água e minério, faísca 1 e 2, ponto de contagem (2 × 2 no canto do 7º), vapor 1 e 2, nutriente (10º, grão amarelo 12, 13, 28, para a obra da cama) |

- **Forno:** pedra em silhares com rejunte de barro claro (índice 14), cadinho de barro na boca e fornalha em arco; aceso, brasa e chamas em 8, 11–13 e 16. Na parede, a chaminé sobe pela coluna de trás.
- **Bigorna:** nas rampas de metal da fortificação (cobre 7, 8, 12, 32, 34; ferro 0, 17, 18, 44, 45; ouro 8, 11–13, 16), com tina de água (29–31) e tenaz.
- **Estação da cozinha:** fogareiro baixo de pedra (os mesmos silhares do forno), panela de barro larga na boca (3–6), concha de madeira (9, 10) encostada à direita e fornalha pequena embaixo. Carregada: areia, água e o grão do nutriente separados na panela; cozinhando: mistura dourada (12, 13, 28) com bolhas, brasa baixa e grelha tingida.
- **Cama do hospital (REQ-145):** nicho aberto para cima na fileira de cima, onde o corpo deita (boca), com cabeceira e pé de madeira (9, 10, 3), colchão de pano claro (15, 16), travesseiro à esquerda, coberta vermelha dobrada no pé (32–34) e estrado; na pedra de baixo, a placa branca com a cruz vermelha. Só piso: a cama fica solta na sala. Em obra (pedra, areia e nutriente, desde 2026-12-07), o `WorkshopView` desenha o contorno do lugar com os ícones; pronta, este quadro em cada `Bed` (`AntColony.Beds`); o corpo deitado é desenhado por cima pela `AntSwarmView`.
- **Berço do berçário (13, REQ-197):** móvel solto nas almofadas creme do berçário (5, 6, 14–16): cabeceira em gomos com o favo no meio e raminhos de folha nas pontas; embaixo, a banheira acolchoada com os dois ninhos escuros forrados de folha (23–26) sobre terra fofa (3, 4) nas células 3 e 5, onde a `BroodView` deita a cria (`Crib.Spot`).
- **Carteira da Escola (14, REQ-197):** mesa de pedra (17–20) com o tampo na fileira de cima (a aluna estuda de pé na célula de cima, `Desk.Access`), lousinha de madeira (9, 10) com giz (14–16) e um maço de folhas secas no tampo; dois pés de pedra e o banco de serapilheira trançada (3, 9–11) entre eles.
- **Baia da fazenda (15, REQ-197):** cerca de palha clara trançada (9–11, 14, 15), escolhida para ler sobre o musgo verde da fazenda; o meio de cima (a boca, lugar do pulgão) fica aberto, com um arco de fibra e a esteira de folha; os cochos (células 3 e 5) são só a borda em U com o miolo transparente, porque a areia e a água guardadas são desenhadas pelo terreno atrás; no meio de baixo, o painel com o pingo de melada (7, 13).
- **Contorno:** índice 0 na volta do bloco (nos três postos do REQ-197, na volta da silhueta, porque são móveis soltos), como o contorno da terra; o tracejado da obra em 15 com sombra 0 por dentro.
- Minério, barra e equipamento na boca não estão aqui: são os sprites `Art/Ants/Item_*`.
